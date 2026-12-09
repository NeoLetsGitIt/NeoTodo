import { currentUserQueryOptions } from "@neo/react";
import { type UserDto, useGetMe } from "@neo/todo-api";

export interface Session {
  user: UserDto | null;
  isLoading: boolean;
}

/** 현재 로그인 사용자. 서버의 쿠키 로그인 상태를 /api/account/me 로 확인한다 (401 = 로그인 안 함). */
export function useSession(): Session {
  const me = useGetMe({ query: currentUserQueryOptions });
  return { user: me.data ?? null, isLoading: me.isPending && !me.isError };
}
