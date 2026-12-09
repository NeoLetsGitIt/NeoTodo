import type { Catalogs } from "@neo/i18n";
// 클라이언트 화면 문구 — 웹·모바일이 같은 파일을 쓴다 (C# 클라이언트도 같은 파일을 쓸 수 있다).
import en from "../../../../src/Services/Todo/Neo.Todo.Contracts/Localization/todo-client.en.json";
import ko from "../../../../src/Services/Todo/Neo.Todo.Contracts/Localization/todo-client.ko.json";

export const todoCatalogs: Catalogs = { ko, en };
