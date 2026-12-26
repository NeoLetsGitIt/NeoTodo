import { configureNeoClient } from "@neo/client";
import { NeoI18nProvider } from "@neo/react";
import { todoCatalogs } from "@neo/todo-api/i18n";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { TodoPage } from "./TodoPage";

const pad = (n: number) => String(n).padStart(3, "0");
let lists: { listId: number; name: string; createdTime: string; rowVersion: number }[];
let items: { itemId: number; listId: number; title: string; isDone: boolean }[];

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });

/** 서버 흉내: 목록 API 의 거르기와 쪽 나누기 */
function serve(input: RequestInfo | URL): Response {
  const url = new URL(input instanceof Request ? input.url : String(input), "http://localhost");
  const paged = <T,>(all: T[]) => {
    const page = Number(url.searchParams.get("page") ?? 1);
    const size = Number(url.searchParams.get("size") ?? 20);
    const totalPages = Math.ceil(all.length / size);
    return json({
      items: all.slice((page - 1) * size, page * size),
      page,
      size,
      totalCount: all.length,
      totalPages,
      hasPrevious: page > 1,
      hasNext: page < totalPages,
    });
  };
  if (url.pathname === "/api/todo/lists") return paged(lists);
  const one = /^\/api\/todo\/lists\/(\d+)$/.exec(url.pathname);
  if (one) {
    const found = lists.find((l) => l.listId === Number(one[1]));
    return found ? json(found) : json({ title: "없음", status: 404 }, 404);
  }
  if (url.pathname === "/api/todo/items") {
    const done = url.searchParams.get("isDone");
    const listId = Number(url.searchParams.get("listId"));
    return paged(
      items.filter((i) => i.listId === listId && (done === null || String(i.isDone) === done)),
    );
  }
  return json({ title: "없음", status: 404 }, 404);
}

const open = (path: string) =>
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <NeoI18nProvider catalogs={todoCatalogs} locale="ko">
        <MemoryRouter initialEntries={[path]}>
          <Routes>
            <Route path="/" element={<TodoPage />} />
            <Route path="/lists/:listId" element={<TodoPage />} />
          </Routes>
        </MemoryRouter>
      </NeoI18nProvider>
    </QueryClientProvider>,
  );

beforeEach(() => {
  configureNeoClient({ baseUrl: "http://localhost" });
  lists = Array.from({ length: 130 }, (_, i) => ({
    listId: i + 1,
    name: `목록 ${pad(i + 1)}`,
    createdTime: "2026-12-27T00:00:00Z",
    rowVersion: 1,
  }));
  items = Array.from({ length: 130 }, (_, i) => ({
    itemId: i + 1,
    listId: 1,
    title: `할일 ${pad(i + 1)}`,
    isDone: i < 5,
    priority: 1,
    rowVersion: 1,
  }));
  vi.stubGlobal("fetch", async (input: RequestInfo | URL) => serve(input));
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

test("100개가 넘는 할일도 다음 쪽에서 볼 수 있다", async () => {
  lists = lists.slice(0, 1);
  open("/lists/1");
  await screen.findByText("할일 001");
  expect(screen.queryByText("할일 130")).toBeNull();

  fireEvent.click(screen.getByRole("button", { name: "2" }));
  await screen.findByText("할일 130");
});

test("100개가 넘는 목록도 볼 수 있고, 첫 쪽에 없는 목록의 주소로 바로 열 수 있다", async () => {
  open("/lists/130");
  await screen.findByRole("heading", { level: 1, name: "목록 130" });
  expect(screen.queryByRole("link", { name: "목록 130" })).toBeNull();

  fireEvent.click(screen.getByRole("button", { name: "2" }));
  await screen.findByRole("link", { name: "목록 130" });
});

test("쪽 수가 줄면 마지막 쪽을 보여 준다", async () => {
  lists = lists.slice(0, 1);
  open("/lists/1?page=9");
  await screen.findByText("할일 130");
});

test("지워진 목록의 주소면 첫 목록으로 간다", async () => {
  open("/lists/999");
  await screen.findByRole("heading", { level: 1, name: "목록 001" });
});
