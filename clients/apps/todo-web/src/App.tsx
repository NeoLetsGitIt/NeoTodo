import { useNeoI18n } from "@neo/react";
import { LanguageSelect } from "@neo/react/web";
import { useCookieLogout } from "@neo/todo-api";
import { Button } from "@neo/ui";
import { useQueryClient } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { Link, Navigate, Outlet, Route, Routes } from "react-router";
import { LoginPage } from "./pages/LoginPage";
import { TodoItemPage } from "./pages/TodoItemPage";
import { TodoPage } from "./pages/TodoPage";
import { useSession } from "./session";

export function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route
          index
          element={
            <RequireLogin>
              <TodoPage />
            </RequireLogin>
          }
        />
        <Route
          path="lists/:listId"
          element={
            <RequireLogin>
              <TodoPage />
            </RequireLogin>
          }
        />
        <Route
          path="items/:itemId"
          element={
            <RequireLogin>
              <TodoItemPage />
            </RequireLogin>
          }
        />
        <Route path="login" element={<LoginPage />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  );
}

/** 할일은 모두 로그인이 필요하다 (model/Todo 의 read="authenticated"). */
function RequireLogin({ children }: { children: ReactNode }) {
  const { user, isLoading } = useSession();
  if (isLoading) return null;
  return user ? children : <Navigate to="/login" replace />;
}

function Layout() {
  const { t } = useNeoI18n();
  const { user } = useSession();
  const queryClient = useQueryClient();
  const logout = useCookieLogout({ mutation: { onSuccess: () => queryClient.resetQueries() } });

  return (
    <div className="min-h-screen">
      <header className="border-b border-line bg-surface">
        <div className="mx-auto flex max-w-5xl items-center gap-4 px-4 py-3">
          <Link to="/" className="font-bold">
            Neo Todo
          </Link>
          <span className="flex-1" />
          <LanguageSelect />
          {user ? (
            <>
              <span className="text-sm text-muted">{user.displayName ?? user.email}</span>
              <Button variant="ghost" onClick={() => logout.mutate()} disabled={logout.isPending}>
                {t("app.login.logout")}
              </Button>
            </>
          ) : (
            <Link to="/login" className="text-sm text-primary hover:underline">
              {t("app.login.title")}
            </Link>
          )}
        </div>
      </header>
      <main className="mx-auto max-w-5xl px-4 py-8">
        <Outlet />
      </main>
    </div>
  );
}
