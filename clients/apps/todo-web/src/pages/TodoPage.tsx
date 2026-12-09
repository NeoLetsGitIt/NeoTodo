import { ifMatch, isVersionMismatch } from "@neo/client";
import { useNeoI18n, useServerErrors } from "@neo/react";
import { Alert, Loading, Select, TextInput } from "@neo/react/web";
import {
  createTodoItem,
  createTodoList,
  deleteTodoList,
  type TodoItemDto,
  type TodoListDto,
  TodoPriority,
  updateTodoItem,
  useGetTodoItems,
  useGetTodoLists,
} from "@neo/todo-api";
import { Button } from "@neo/ui";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Link, Navigate, useNavigate, useParams, useSearchParams } from "react-router";
import { isTodoQuery, priorities, today } from "../todo";

type Filter = "all" | "open" | "done";
const doneParam: Record<Filter, boolean | undefined> = { all: undefined, open: false, done: true };

export function TodoPage() {
  const { t } = useNeoI18n();
  const params = useParams();
  const lists = useGetTodoLists({ size: 100 });

  if (lists.isPending) return <Loading>{t("app.common.loading")}</Loading>;
  if (lists.isError) return <Alert message={t("app.common.api_error")} />;

  const all = lists.data.items;
  const listId = params.listId ? Number(params.listId) : undefined;
  const current = all.find((l) => l.listId === listId);
  // 주소에 목록이 없거나 지워진 목록이면 첫 목록으로
  const first = all[0];
  if (!current && first) return <Navigate to={`/lists/${first.listId}`} replace />;

  return (
    <div className="grid gap-8 md:grid-cols-[14rem_1fr]">
      <ListsPanel lists={all} currentId={current?.listId} />
      {current ? (
        <ItemsPanel list={current} />
      ) : (
        <p className="text-muted">{t("app.todo.no_lists")}</p>
      )}
    </div>
  );
}

function ListsPanel({ lists, currentId }: { lists: TodoListDto[]; currentId?: number }) {
  const { t } = useNeoI18n();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [name, setName] = useState("");
  const errors = useServerErrors({ fallback: t("app.common.api_error") });

  const add = useMutation({
    mutationFn: (value: string) => createTodoList({ name: value }),
    ...errors.handlers,
    onSuccess: async (created) => {
      setName("");
      await queryClient.invalidateQueries({ predicate: isTodoQuery });
      navigate(`/lists/${created.listId}`);
    },
  });

  return (
    <aside className="space-y-4">
      <h2 className="text-sm font-semibold uppercase text-muted">{t("app.todo.lists")}</h2>
      <nav className="flex flex-col gap-1">
        {lists.map((l) => (
          <Link
            key={l.listId}
            to={`/lists/${l.listId}`}
            className={`rounded-neo px-3 py-2 text-sm ${l.listId === currentId ? "bg-primary text-white" : "hover:bg-canvas"}`}
          >
            {l.name}
          </Link>
        ))}
      </nav>
      <form
        className="space-y-2"
        onSubmit={(e) => {
          e.preventDefault();
          add.mutate(name);
        }}
      >
        <TextInput
          value={name}
          onChange={(e) => {
            errors.clearField("name");
            setName(e.target.value);
          }}
          placeholder={t("app.todo.new_list")}
          aria-label={t("app.todo.new_list")}
          invalid={!!errors.field("name")}
        />
        <Alert message={errors.field("name") ?? errors.message} />
        <Button type="submit" variant="secondary" className="w-full" disabled={add.isPending}>
          {t("app.todo.add_list")}
        </Button>
      </form>
    </aside>
  );
}

function ItemsPanel({ list }: { list: TodoListDto }) {
  const { t } = useNeoI18n();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [search, setSearch] = useSearchParams();
  const filter = (search.get("filter") as Filter | null) ?? "all";
  // 생성 목록 API 의 거르기 (<List filter="list_id,is_done">) — GET /api/todo/items?listId=&isDone=
  const items = useGetTodoItems({ listId: list.listId, isDone: doneParam[filter], size: 100 });

  const [title, setTitle] = useState("");
  const [due, setDue] = useState("");
  const [priority, setPriority] = useState<TodoPriority>(TodoPriority.Normal);
  const errors = useServerErrors({
    fallback: t("app.common.api_error"),
    intercept: (e) => {
      if (!isVersionMismatch(e)) return false;
      void queryClient.invalidateQueries({ predicate: isTodoQuery });
      errors.show(t("app.todo.conflict"));
      return true;
    },
  });
  const refresh = () => queryClient.invalidateQueries({ predicate: isTodoQuery });

  const add = useMutation({
    mutationFn: () =>
      createTodoItem({ listId: list.listId, title, dueDate: due || null, priority, isDone: false }),
    ...errors.handlers,
    onSuccess: async () => {
      setTitle("");
      setDue("");
      setPriority(TodoPriority.Normal);
      await refresh();
    },
  });

  // 완료 체크: 조회한 값 그대로 isDone 만 바꿔 저장 (If-Match = 조회한 행 버전)
  const toggle = useMutation({
    mutationFn: (item: TodoItemDto) =>
      updateTodoItem(
        item.itemId,
        {
          listId: item.listId,
          title: item.title,
          notes: item.notes,
          dueDate: item.dueDate,
          priority: item.priority,
          isDone: !item.isDone,
        },
        { "If-Match": ifMatch(item.rowVersion) },
      ),
    ...errors.handlers,
    onSuccess: refresh,
  });

  const removeList = useMutation({
    mutationFn: () => deleteTodoList(list.listId, { "If-Match": ifMatch(list.rowVersion) }),
    ...errors.handlers,
    onSuccess: async () => {
      await refresh();
      navigate("/");
    },
  });

  const now = today();

  return (
    <section className="space-y-6">
      <div className="flex items-center justify-between gap-4">
        <h1 className="text-2xl font-bold">{list.name}</h1>
        <Button
          variant="ghost"
          disabled={removeList.isPending}
          onClick={() => {
            if (window.confirm(t("app.todo.delete_list_confirm", list.name))) removeList.mutate();
          }}
        >
          {t("app.todo.delete_list")}
        </Button>
      </div>

      <form
        className="flex flex-wrap items-start gap-2 rounded-neo border border-line bg-surface p-4"
        onSubmit={(e) => {
          e.preventDefault();
          add.mutate();
        }}
      >
        <div className="min-w-48 flex-1">
          <TextInput
            value={title}
            onChange={(e) => {
              errors.clearField("title");
              setTitle(e.target.value);
            }}
            placeholder={t("app.todo.new_item")}
            aria-label={t("app.todo.new_item")}
            invalid={!!errors.field("title")}
          />
        </div>
        <div className="w-40">
          <TextInput
            type="date"
            value={due}
            onChange={(e) => setDue(e.target.value)}
            aria-label={t("app.todo.due")}
          />
        </div>
        <div className="w-28">
          <Select
            value={priority}
            onChange={(e) => setPriority(Number(e.target.value) as TodoPriority)}
            aria-label={t("app.todo.priority")}
          >
            {priorities.map((p) => (
              <option key={p} value={p}>
                {t(`app.todo.priority.${p}`)}
              </option>
            ))}
          </Select>
        </div>
        <Button type="submit" disabled={add.isPending}>
          {t("app.todo.add")}
        </Button>
      </form>
      <Alert message={errors.field("title") ?? errors.message} />

      <div className="flex gap-1">
        {(["all", "open", "done"] as const).map((f) => (
          <Button
            key={f}
            variant={f === filter ? "secondary" : "ghost"}
            onClick={() => setSearch(f === "all" ? {} : { filter: f })}
          >
            {t(`app.todo.filter.${f}`)}
          </Button>
        ))}
      </div>

      {items.isPending && <Loading>{t("app.common.loading")}</Loading>}
      {items.isError && <Alert message={t("app.common.api_error")} />}
      {items.data && (
        <ul className="divide-y divide-line rounded-neo border border-line bg-surface">
          {items.data.items.map((item) => {
            const overdue = !item.isDone && !!item.dueDate && item.dueDate < now;
            return (
              <li key={item.itemId} className="flex items-center gap-3 px-4 py-3">
                <input
                  type="checkbox"
                  className="size-4"
                  checked={item.isDone}
                  disabled={toggle.isPending}
                  onChange={() => toggle.mutate(item)}
                  aria-label={item.title}
                />
                <Link
                  to={`/items/${item.itemId}`}
                  className={`flex-1 truncate ${item.isDone ? "text-muted line-through" : "font-medium"}`}
                >
                  {item.title}
                </Link>
                {item.priority === TodoPriority.High && !item.isDone && (
                  <span className="rounded-neo bg-danger px-2 py-0.5 text-xs text-white">
                    {t(`app.todo.priority.${TodoPriority.High}`)}
                  </span>
                )}
                {item.dueDate && (
                  <span
                    className={`text-sm ${overdue ? "font-semibold text-danger" : "text-muted"}`}
                  >
                    {overdue && `${t("app.todo.overdue")} · `}
                    {item.dueDate}
                  </span>
                )}
              </li>
            );
          })}
          {items.data.items.length === 0 && (
            <li className="px-4 py-6 text-center text-sm text-muted">{t("app.todo.empty")}</li>
          )}
        </ul>
      )}
    </section>
  );
}
