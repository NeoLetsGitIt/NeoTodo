import { ifMatch, isVersionMismatch } from "@neo/client";
import { useNeoI18n, useServerErrors } from "@neo/react";
import { Alert, Field, Loading, Select, TextArea, TextInput } from "@neo/react/web";
import {
  deleteTodoItem,
  type SaveTodoItemRequest,
  type TodoPriority,
  updateTodoItem,
  useGetTodoItem,
  useGetTodoLists,
} from "@neo/todo-api";
import { Button } from "@neo/ui";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { isTodoQuery, priorities } from "../todo";

/** 할일 하나 수정 — 제목 · 메모 · 마감일 · 우선순위 · 목록 이동 · 완료 · 삭제. */
export function TodoItemPage() {
  const { t } = useNeoI18n();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const itemId = Number(useParams().itemId);
  const item = useGetTodoItem(itemId);
  const lists = useGetTodoLists({ size: 100 });
  const [form, setForm] = useState<SaveTodoItemRequest | null>(null);
  const errors = useServerErrors({
    fallback: t("app.common.api_error"),
    intercept: (e) => {
      if (!isVersionMismatch(e)) return false;
      void item.refetch(); // 최신 값과 행 버전을 다시 받아 폼을 채운다
      errors.show(t("app.todo.conflict"));
      return true;
    },
  });

  useEffect(() => {
    if (item.data) {
      const d = item.data;
      setForm({
        listId: d.listId,
        title: d.title,
        notes: d.notes,
        dueDate: d.dueDate,
        priority: d.priority,
        isDone: d.isDone,
      });
    }
  }, [item.data]);

  const back = async (listId: number) => {
    await queryClient.invalidateQueries({ predicate: isTodoQuery });
    navigate(`/lists/${listId}`);
  };
  // If-Match = 조회한 행 버전. 그 사이 다른 곳에서 바뀌었으면 412 → 위의 intercept
  const save = useMutation({
    mutationFn: (data: SaveTodoItemRequest) =>
      updateTodoItem(itemId, data, { "If-Match": ifMatch(item.data?.rowVersion ?? 0) }),
    ...errors.handlers,
    onSuccess: (saved) => back(saved.listId),
  });
  const remove = useMutation({
    mutationFn: () => deleteTodoItem(itemId, { "If-Match": ifMatch(item.data?.rowVersion ?? 0) }),
    ...errors.handlers,
    onSuccess: () => back(item.data?.listId ?? 0),
  });

  if (item.isPending || !form) return <Loading>{t("app.common.loading")}</Loading>;
  if (item.isError) return <Alert message={item.error.message} />;

  const set = <K extends keyof SaveTodoItemRequest>(key: K, value: SaveTodoItemRequest[K]) => {
    errors.clearField(key);
    setForm((f) => (f ? { ...f, [key]: value } : f));
  };
  const busy = save.isPending || remove.isPending;

  return (
    <section className="mx-auto max-w-xl space-y-6">
      <Link to={`/lists/${item.data.listId}`} className="text-sm text-primary hover:underline">
        ← {t("app.common.back")}
      </Link>
      <h1 className="text-2xl font-bold">{t("app.todo.edit_title")}</h1>
      <Alert message={errors.message} />

      <form
        className="space-y-4 rounded-neo border border-line bg-surface p-6"
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate(form);
        }}
      >
        <fieldset disabled={busy} className="space-y-4">
          <Field label={t("app.todo.item_title")} error={errors.field("title")}>
            <TextInput
              value={form.title}
              onChange={(e) => set("title", e.target.value)}
              invalid={!!errors.field("title")}
            />
          </Field>
          <Field label={t("app.todo.notes")} error={errors.field("notes")}>
            <TextArea
              rows={4}
              value={form.notes ?? ""}
              onChange={(e) => set("notes", e.target.value || null)}
            />
          </Field>
          <div className="grid grid-cols-3 gap-4">
            <Field label={t("app.todo.due")}>
              <TextInput
                type="date"
                value={form.dueDate ?? ""}
                onChange={(e) => set("dueDate", e.target.value || null)}
              />
            </Field>
            <Field label={t("app.todo.priority")}>
              <Select
                value={form.priority}
                onChange={(e) => set("priority", Number(e.target.value) as TodoPriority)}
              >
                {priorities.map((p) => (
                  <option key={p} value={p}>
                    {t(`app.todo.priority.${p}`)}
                  </option>
                ))}
              </Select>
            </Field>
            <Field label={t("app.todo.lists")} error={errors.field("listId")}>
              <Select value={form.listId} onChange={(e) => set("listId", Number(e.target.value))}>
                {lists.data?.items.map((l) => (
                  <option key={l.listId} value={l.listId}>
                    {l.name}
                  </option>
                ))}
              </Select>
            </Field>
          </div>
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              className="size-4"
              checked={form.isDone}
              onChange={(e) => set("isDone", e.target.checked)}
            />
            {t("app.todo.done")}
          </label>
        </fieldset>

        <div className="flex gap-2">
          <Button type="submit" disabled={busy}>
            {t("app.todo.save")}
          </Button>
          <Button
            variant="danger"
            disabled={busy}
            onClick={() => {
              if (window.confirm(t("app.todo.delete_confirm", item.data.title))) remove.mutate();
            }}
          >
            {t("app.todo.delete")}
          </Button>
        </div>
      </form>
    </section>
  );
}
