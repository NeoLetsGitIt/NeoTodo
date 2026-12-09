import { queryKeyStartsWith } from "@neo/react";
import { TodoPriority } from "@neo/todo-api";

/** 할일 · 목록 캐시를 모두 무효화하는 조건 (쿼리 키가 "/api/todo" 로 시작). */
export const isTodoQuery = queryKeyStartsWith("/api/todo");

/** 오늘 날짜 (yyyy-MM-dd, 브라우저 지역 기준) — 마감일 비교용. */
export function today(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}

/** 선택 상자 순서 — 생성 enum (서버 TodoPriority 의 이름 그대로). */
export const priorities = [TodoPriority.Low, TodoPriority.Normal, TodoPriority.High] as const;
