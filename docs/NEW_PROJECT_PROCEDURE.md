# Neo.net 으로 새 프로젝트 만들기 — 할일관리 앱(NeoTodo)을 만들며 정리한 절차

이 저장소는 Neo.net 프레임워크를 **패키지로 받아** 만든 첫 앱이다. 아래는 실제로 거친 순서이며,
각 단계에서 **도구가 해 준 것**과 **내가 직접 해야 했던 것**을 나눠 적었다. 마지막 절은 프레임워크에서 고칠 만한 점이다.

| 항목 | 값 |
|---|---|
| 앱 | 할일관리 — 목록(TodoList) · 할일(TodoItem, 목록 삭제 시 함께 삭제) · 마감일 · 우선순위 · 완료 |
| 화면 | React (Vite) — `clients/apps/todo-web` |
| 데이터 | 엔티티 XML → 코드 생성, EF Core 저장소 (`-Model -Data ef`) |
| DB | 개발: PostgreSQL 17 (localhost:5433), 테스트: SQLite 메모리 |
| 프레임워크 | `0.1.0-local.1` (Neo.net 의 `pack-framework.ps1` 로 만든 로컬 배포본) |

---

## 0. 한눈에 보기

| # | 단계 | 명령 / 작업 | 손으로 한 것 |
|---|---|---|---|
| 1 | 준비 (한 번) | .NET 10 · Node 24.15+ · 패키지 피드 | 피드 등록 |
| 2 | 저장소 | `dotnet new neo-solution` | — |
| 3 | 서비스 | `./scripts/new-service.ps1 -Name Todo -Model -Data ef` | — |
| 4 | 예시 걷어내기 | 템플릿 예시 Item(손코드) · Note(생성) 삭제 | 파일 9개 삭제 · 4개 수정 |
| 5 | 엔티티 정의 | `model/Todo/Todo.entity.xml` → `dotnet neo-codegen generate` | XML 작성 |
| 6 | 마이그레이션 | `./scripts/add-migration.ps1 -Service Todo -Name InitialCreate` | — |
| 7 | 서버 손코드 | 검증 훅 · 추가 조회 · 엔드포인트 · 시드 | C# 파일 4개 추가 · 3개 수정 |
| 8 | 테스트 | API 테스트 · OpenAPI 계약 갱신 | 테스트 1개 파일 |
| 9 | 화면 | `npm run generate` → React 화면 | 페이지 2개 · 도우미 1개 · 문구 |
| 10 | 로컬 실행 | `appsettings.Development.json` → 서버 + Vite | DB 설정 |
| 11 | 마무리 검사 | 빌드(경고=오류) · 테스트 · lint · `--check` | — |

생성된 코드는 C# 18개 파일(Dto · 요청 · 서비스 · 저장소 · EF 구성 · API) + 4개 엔진 마이그레이션 + TS 클라이언트.
직접 쓴 코드는 C# 약 240줄(테스트 140줄 포함), TS/TSX 약 570줄, XML 50줄.

---

## 1. 준비 (처음 한 번)

- .NET SDK 10, Node 24.15 이상 (24.14 는 `jsdom` 이 EBADENGINE 경고를 낸다 — 동작은 함)
- 패키지 피드
  - 정식: GitHub Packages — `read:packages` 토큰을 `NEO_PACKAGES_TOKEN` 환경 변수에, `dotnet nuget add source …` (Neo.net `docs/DISTRIBUTION.md` §1.1)
  - **이번에는** 아직 올리지 않은 버전이라 Neo.net 저장소에서 로컬 배포본을 만들어 썼다:
    ```powershell
    # Neo.net 저장소에서
    ./scripts/pack-framework.ps1 -Version 0.1.0-local.1        # artifacts/nuget, artifacts/npm
    ```

## 2. 저장소 만들기

```powershell
dotnet new install D:\Dev\GitHub\NeoLetsGitIt\Neo.net\artifacts\nuget\Neo.Templates.0.1.0-local.1.nupkg   # 정식: dotnet new install Neo.Templates
dotnet new neo-solution -n NeoTodo -o D:\Work\NeoTodo
cd D:\Work\NeoTodo
git init
```

- 만들어지는 것: `NeoTodo.sln`, `Directory.Packages.props` (`NeoVersion` = 템플릿 버전), `nuget.config`, `dotnet-tools.json` (생성기 `neo-codegen`, `dotnet-ef`), `scripts/` (new-service · add-migration · update-neo), `docker-compose.yml`, CI 워크플로
- 로컬 배포본을 쓸 때만: `nuget.config` 의 `neo` 피드 주소를 `…/Neo.net/artifacts/nuget` 폴더로 바꿨다 (정식 배포 후에는 손대지 않는다)

## 3. 서비스 만들기

```powershell
./scripts/new-service.ps1 -Name Todo -Web react -Model -Data ef -LocalPackages D:\Dev\GitHub\NeoLetsGitIt\Neo.net\artifacts
#                                                                ^ 로컬 npm 묶음을 쓸 때만. 정식 배포 후에는 빼고
```

스크립트가 한 번에 해 준 것 (약 3분):

1. 템플릿 설치 → `src/Services/Todo/Neo.Todo.{Domain,Contracts,Application,Infrastructure,Migrations.×4,Web}`, `tests/Services/Neo.Todo.Tests`
2. `model/Todo/` (`neo-codegen.json` · 예시 `Todo.entity.xml`) → 코드 생성
3. 솔루션 등록 → 빌드
4. 4개 엔진 초기 마이그레이션
5. OpenAPI 계약(`clients/openapi/todo.json`) → `npm install` → TS 클라이언트(`clients/packages/todo-api`) 생성

PowerShell 에서 `*>` 로 출력을 받으면 npm 경고가 `NativeCommandError` 처럼 보이지만 종료 코드는 0 — 무시해도 된다.

## 4. 템플릿 예시 걷어내기 (손으로)

템플릿에는 예시가 **두 벌** 들어 있다: 손코드 예시 `Item` (EF + 서비스 + API + 화면)과 생성 예시 `Note`.
실제 앱에는 둘 다 필요 없어서 지웠다.

| 삭제 | 수정 |
|---|---|
| `Neo.Todo.Domain/Items.cs` | `Infrastructure/Persistence/TodoDbContext.cs` — `DbSet<Item>` · `ItemConfiguration` 제거 |
| `Neo.Todo.Application/ItemService.cs` | `Infrastructure/DependencyInjection.cs` — Item 시드 → 새 시드 (§7) |
| `Neo.Todo.Contracts/ItemContracts.cs` | `Web/Program.cs` — `MapItemsApi()` · `MapNoteApi()` → 새 API |
| `Neo.Todo.Web/Api/ItemsApi.cs` | 문구 `*.json` — `item.*` 키 → `todo.*` |
| `Neo.Todo.Infrastructure/NoteEntityConfiguration.cs` (EF 손코드 훅 예시) | |
| `tests/…/ItemsApiTests.cs` (테스트용 `TodoFactory` 도 여기 있었다 → 새 테스트 파일로 옮김), `NotesApiTests.cs` | |
| `clients/apps/todo-web/src/pages/ItemsPage.tsx`, `ItemEditPage.tsx` | |
| `src/Services/Todo/Neo.Todo.Migrations.*/Migrations/` (Note · Items 가 든 초기 마이그레이션 — 아직 배포 전이라 지우고 §6 에서 다시 만든다) | |

`Neo.Todo.Domain` 프로젝트는 비어 남는다 — EF 모드에서는 저장 엔티티가 Infrastructure 에 생성된다 (도메인 규칙은 Application 훅에).

## 5. 엔티티 정의 → 코드 생성

`model/Todo/Todo.entity.xml` 을 고쳐 썼다 (전체는 파일 참고):

```xml
<Domain name="Todo" errorPrefix="TD">
  <Enum name="TodoPriority" type="uint8"> Low=0 · Normal=1 · High=2 </Enum>
  <Entity id="1" name="TodoList" plural="TodoLists">          <!-- list_id · name(50) · created_time · row_version, UX_TodoList_name -->
    <Api mode="crud" route="lists" read="authenticated" write="authenticated" />
  </Entity>
  <Entity id="2" name="TodoItem" plural="TodoItems">          <!-- item_id · list_id · title(200) · notes · due_date(date) · priority · is_done · … -->
    <Reference name="FK_TodoItem_TodoList" fields="list_id" entity="TodoList" onDelete="cascade" />
    <Index name="IX_TodoItem_list_id_is_done" fields="list_id,is_done" />
    <Api mode="crud" route="items" read="authenticated" write="authenticated" />
  </Entity>
</Domain>
```

```powershell
dotnet neo-codegen generate model/Todo --allow-drop    # 예시 Note 를 지웠으므로 --allow-drop
```

생성된 것 (`Generated/` — 직접 고치지 않는다):

| 계층 | 파일 |
|---|---|
| Contracts | `TodoListDto` · `TodoItemDto` · `Save…Request` (DataAnnotations: 길이 · enum) · `TodoPriority` · `TodoRoutes` (`api/todo/lists` …) |
| Application | `I…Service` + `…Service` (partial — 훅 `OnValidate` · `OnCreated` · `OnDeleting` …), `I…Repository`, DI 등록 |
| Infrastructure | `…Entity` + EF 구성 (키 · 길이 · 유니크 · 외래 키 cascade · 인덱스 · 동시성 토큰), EF 저장소, DI 등록 |
| Web | `MapTodoListApi()` · `MapTodoItemApi()` — 목록(검색 · 쪽) · 조회 · 생성 201 · 수정/삭제 (ETag / If-Match → 412) · 409 (중복 · 외래 키) |

DbContext 에 `DbSet` 을 더할 필요는 없다 — `NeoIdentityDbContext` 가 어셈블리의 생성 구성을 찾아 적용한다.

## 6. 마이그레이션 (4개 엔진)

```powershell
./scripts/add-migration.ps1 -Service Todo -Name InitialCreate
```

생성 → SQL Server · MariaDB · PostgreSQL · MySQL 마이그레이션을 한 번에 만든다.
이후 XML 을 고칠 때마다 같은 명령에 새 이름 (`-Name AddTags` 등). 실수로 만들었으면 `-Remove`.

## 7. 서버 손코드

생성 코드가 해 주지 않는 것만 썼다. (0.1.0-local.5 에서 아래 손코드 대부분을 생성 기능으로 바꿨다 — §13)

| 파일 | 내용 | 왜 필요했나 |
|---|---|---|
| `Application/TodoValidation.cs` | `partial class TodoListService/TodoItemService` 의 `OnValidate` — 공백뿐인 이름 · 제목 → 400 | 생성 검증은 `[Required(AllowEmptyStrings = true)]` 라 빈 문자열을 통과시킨다 |
| `Application/Localization/todo-app.{ko,en}.json` | 위 메시지 | 다국어 (`NeoText.Get`) |
| `Application/TodoItemQueries.cs` | `ITodoItemQueries.ListByListAsync(listId, done, page)` | 생성 목록 API 는 검색어 · 쪽만 받는다 — "한 목록의 할일, 완료 여부로 거르기"가 없다 |
| `Infrastructure/TodoItemRepository.cs` | 생성 저장소의 **partial** 에 위 인터페이스 구현 (생성 코드의 `Rows` · `Map` 재사용, 안 한 일 → 마감일 → 우선순위 순) | 〃 |
| `Infrastructure/DependencyInjection.cs` | `ITodoItemQueries` 등록 (같은 저장소 인스턴스), 시드: 목록이 없으면 "할일" 하나 | |
| `Web/Api/TodoListItemsApi.cs` | 생성 그룹에 `GET api/todo/lists/{listId}/items?done=` 추가 (`MapTodoListApi().MapTodoListItems()`) | 생성 API 가 그룹을 돌려주므로 같은 경로 아래에 붙인다 |
| `Web/Program.cs` | `MapTodoListApi().MapTodoListItems(); MapTodoItemApi();` | |

## 8. 테스트

- `tests/Services/Neo.Todo.Tests/TodoApiTests.cs` — 로그인 필요 · 빈 이름 400 · 중복 이름 / 없는 목록 409 · 목록별 조회 정렬 · ETag 412 · 목록 삭제 시 할일 cascade (6개, SQLite 메모리에서 생성 EF 저장소 그대로)
- **주의**: `WebApplicationFactory` 는 Development 환경으로 돈다. §10 처럼 개발 DB 를 `appsettings.Development.json` 에 두면 테스트가 개발 DB 로 붙으므로, 테스트 팩토리에서 `Neo:Database:Provider = SqliteMemory` 로 고정했다
- API 가 바뀌면 OpenAPI 계약 테스트가 실패한다 → 한 번 갱신:
  ```powershell
  $env:NEO_UPDATE_OPENAPI = '1'; dotnet test tests/Services/Neo.Todo.Tests; Remove-Item Env:NEO_UPDATE_OPENAPI
  ```

## 9. 화면 (React)

```powershell
cd clients
npm run generate -w @neo/todo-api      # clients/openapi/todo.json → TanStack Query 훅 · 타입
```

| 파일 | 내용 |
|---|---|
| `src/App.tsx` | 경로 `/`, `/lists/:listId`, `/items/:itemId`, `/login` + 로그인 필요 가드 |
| `src/pages/TodoPage.tsx` | 왼쪽 목록(추가) · 오른쪽 할일(추가 · 완료 체크 · 전체/할 일/완료 필터 · 기한 지남 · 목록 삭제) |
| `src/pages/TodoItemPage.tsx` | 할일 수정 (제목 · 메모 · 마감일 · 우선순위 · 목록 이동 · 완료 · 삭제), 412 면 최신 값으로 다시 채움 |
| `src/todo.ts` | `ifMatch(rowVersion)` · 412 판별 · 캐시 무효화 조건 |
| `src/pages/LoginPage.tsx` | 로그인 후 이동 경로 `/items` → `/` |
| `Contracts/Localization/todo-client.{ko,en}.json` | 화면 문구 (`app.todo.*`) |

- 서버 검증 오류(ProblemDetails)는 `useServerErrors` 가 필드별 / 한 줄로 나눠 준다 — 400 · 409 를 따로 처리할 코드가 없었다
- 수정 · 삭제는 If-Match 가 필요한데 orval 훅은 호출마다 헤더를 넘길 수 없어서 생성 함수(`updateTodoItem(id, body, ifMatch(v))`)를 `useMutation` 으로 감쌌다
- `TodoPriority` 는 TS 에서 `{ NUMBER_0: 0, … }` 로 생성된다 (이름이 사라짐) → 화면은 숫자 0 · 1 · 2 로 다뤘다
- (위 두 가지는 §13 에서 생성 기능으로 바꿨다)

## 10. 로컬 실행 (PostgreSQL)

`src/Services/Todo/Neo.Todo.Web/appsettings.Development.json`:

```jsonc
"Database": {
  "Provider": "PostgreSql",
  "ConnectionString": "Host=localhost;Port=5433;Database=neo_todo;Username=postgres",   // 비밀번호는 pgpass.conf 에서
  "InitializeMode": "Migrate"                                                          // 시작할 때 마이그레이션 (DB 가 없으면 만든다)
}
```

```powershell
dotnet run --project src/Services/Todo/Neo.Todo.Web       # API http://localhost:5200
cd clients; npm run dev -w @neo/todo-web                  # 화면 http://localhost:5173/app/ (/api 는 5200 으로 프록시)
```

- 처음 시작할 때 `An error occurred using the connection to database 'neo_todo'` (ERR) 로그가 한 번 나온다 — DB 가 없는지 확인하는 EF 의 정상 동작이고 바로 만든다
- 회원 가입 → 첫 목록 "할일" (시드) 이 보인다
- 서버 하나로 내보낼 때: `NEO_SPA_OUT=…/Neo.Todo.Web/wwwroot/app npm run build -w @neo/todo-web` → 서버가 `/app` 에서 제공

## 11. 마무리 검사 (CI 와 같은 것)

```powershell
dotnet neo-codegen generate model/Todo --check     # 생성 코드가 XML 과 같은가
dotnet build NeoTodo.sln -warnaserror
dotnet test NeoTodo.sln
cd clients; npm run lint; npm run typecheck; npm run test
```

---

## 12. 해 보고 알게 된 것 — 프레임워크 개선 후보

| # | 겪은 일 | 개선 후보 |
|---|---|---|
| 1 | 예시가 두 벌(Item 손코드 + Note 생성)이라 지우는 데 파일 13개를 만졌다. 초기 마이그레이션도 지우고 다시 만들었다 | **반영됨**: `new-service.ps1 -NoSample` — 회원 기능 · 빈 첫 화면 · 빈 모델 (생성기도 엔티티 없는 모델을 처리) |
| 2 | 생성 목록 API 가 검색어 · 쪽만 받는다 — 외래 키 · bool 로 거르기가 손코드 3개 파일 | **반영됨**: `<List filter="list_id,is_done">` → 쿼리 매개변수 `?listId=&isDone=` · 서비스 · 저장소(EF · SP) 조건 생성 |
| 3 | 데이터가 **로그인한 사람 모두에게 공유**된다 (사용자별 할일이 아님) | **반영됨** (EF 저장소): 필드 `owner="true"` — 추가할 때 로그인 사용자 ID, 조회 · 수정 · 삭제는 그 사람의 행만 (남의 행 404), 남의 목록에 할일을 붙이면 409 |
| 4 | `string` 필드가 빈 문자열을 통과 (`AllowEmptyStrings = true`) — 훅으로 막았다 | **반영됨**: 필드 속성 `notBlank="true"` (빈 문자열 · 공백만 → 400) / `minLength="n"` |
| 5 | TS enum 이 `NUMBER_0` … 으로 생성 | **반영됨**: OpenAPI 에 `x-enum-varnames` (프레임워크 `EnumNamesSchemaFilter`) → `TodoPriority.High` |
| 6 | orval 훅으로 If-Match 를 못 넘겨 생성 함수를 직접 감쌌다 | **반영됨**: 템플릿 orval `headers: true` → 함수 · 훅에 headers 인자, `@neo/client` 의 `ifMatch(rowVersion)` · `isVersionMismatch` |
| 7 | 테스트 팩토리가 Development 환경이라 개발 DB 설정을 따라간다 | **반영됨**: 템플릿 `<이름>Factory` 가 SqliteMemory · EnsureCreated 로 고정 |
| 8 | `appsettings.json` 의 DB 예시 주석이 연결 문자열에 비밀번호를 넣는 모양 | **반영됨**: 비밀번호 없는 예시 (SQL Server Windows 인증, PostgreSQL pgpass, MySQL·MariaDB 환경 변수) |
| 9 | `LoginPage` 가 로그인 후 `/items` 로 고정 이동 | **반영됨**: `/` (첫 화면)로 이동 |
| 10 | 템플릿의 화면 문구 · 메시지가 Item 기준이라 거의 다 바꿨다 | **반영됨** (#1): `-NoSample` 이면 Item 문구가 없다 |
| 11 | (§13) `notBlank` 로 바꾸자 빈 제목 오류가 한국어 화면에서 영어("The Title field is required.") — DataAnnotations 기본 메시지를 그대로 썼다 | **반영됨** (0.1.0-local.5): `ValidationErrors.AddDataAnnotations` 가 `[Required]` · `[StringLength]` · `[MinLength]` · `[Range]` · `[EnumDataType]` … 를 현재 문화권 메시지(`neo.validation.value_*`, 필드 이름 없이)로 바꾼다. 직접 준 `ErrorMessage` 는 그대로 |
| 12 | (§13) `update-neo.ps1` 이 TS 패키지 설정(`clients/packages/*-api/orval.config.ts`)은 갱신하지 않아 `headers: true` 를 손으로 넣었다 | **반영됨** (0.1.0-local.6): `update-neo.ps1` 이 새 템플릿으로 같은 서비스를 임시로 만들어 TS 설정(orval · fetcher · vite · tsconfig …)을 비교하고 다른 파일을 알려 준다 (템플릿 것은 `artifacts/neo-update/`). `-UpdateClientConfig` 면 바꾸고 클라이언트를 다시 생성 |
| 13 | (#12 를 고치다) `update-neo.ps1` 을 돌릴 때마다 `Directory.Packages.props` 의 한글 주석이 깨졌다 — Windows PowerShell 5.1 의 `Get-Content` 가 BOM 없는 UTF-8 을 cp949 로 읽고 UTF-8 로 다시 썼다. 이 저장소의 첫 커밋에도 깨진 채 들어갔다 | **반영됨** (0.1.0-local.6): UTF-8 로 읽는다. 이 저장소의 파일은 템플릿에서 복원. `test-consumer.ps1` 이 update-neo 를 다시 돌려 한글이 남는지 확인 |
| 14 | (§13) 마이그레이션이 기존 행의 `owner_id` 를 빈 문자열로 채워 아무에게도 안 보였다 — 손으로 UPDATE | **반영됨** (0.1.0-local.7): `add-migration.ps1` 이 알려 주고, `-OwnerDefault <회원 ID>` 면 엔진마다 `UPDATE` 를 마이그레이션에 넣는다 |
| 15 | (§13) 생성 정렬이 엔진의 NULL 정렬을 따라 마감일 없는 할일의 자리가 엔진마다 달랐다 | **반영됨**: `sort="due_date nulls last"` (`nulls first` 도) — 4개 엔진 · EF 가 같은 순서 |
| 16 | (§13) 없는 · 남의 목록으로 할일을 거르면 404 대신 빈 목록 | **반영됨**: `filter="list_id:exists"` — 부모가 없으면 404 |
| 17 | 거르기가 같은 값뿐 — IS NULL · 범위 · 여러 값은 손코드 | **반영됨**: 연산 `null` (`?dueDateIsNull=true`) · `range` (`?dueDateFrom=&dueDateTo=`) · `in` (`?priority=1&priority=2`) |
| 18 | 목록 이동 드롭다운에 `useGetTodoLists({ size: 100 })` — 100개를 넘으면 잘린다 | **반영됨**: `<List options="name">` → `GET /lists/options` (키 · 이름, 최대 500건, 넘으면 400) · `useGetTodoListOptions` |
| 19 | 412 를 화면마다 `intercept` 로 가로채 다시 받고 문구를 보였다 (앱 메시지 `app.todo.conflict`) | **반영됨**: `useServerErrors({ onVersionMismatch })` — 기본 문구 `neo.ui.version_reloaded` |
| 20 | 첫 목록 "할일" 시드가 소유자 저장소에서 `Unauthorized` (앱 시작 때는 로그인한 사람이 없다) | **반영됨**: 가입 훅 `INeoUserCreatedHandler` (새 회원의 범위 안에서 불린다), 범위 바꾸기 `IOwnerScope.As(회원 ID)` |
| 21 | 관리자가 모든 사용자의 데이터를 볼 길이 없다 (생성 저장소는 언제나 로그인 사용자로 거름) | **반영됨**: `using (owners.All()) { … }` 안에서 생성 서비스를 부른다 (권한 검사는 손코드 엔드포인트) |
| 22 | 소유자 필드는 EF 모드만 — SP 서비스는 쓸 수 없었다 | **반영됨**: SP 에 소유자 파라미터 · 조건, 남의 부모 409 (4개 엔진) |
| 23 | `If-Match` 를 빼먹은 클라이언트는 그냥 덮어쓴다 | **반영됨**: `<Api ifMatch="required">` → 없으면 428 |
| 24 | 손코드 CHECK 제약 위반이 500 | **반영됨**: 400 `check` (SP · EF 모두) |
| 25 | 복합 PK 엔티티는 API 를 만들지 않았다 | **반영됨**: `/{a}/{b}` 라우트 · 키 인자 여럿 |
| 26 | 서비스마다 DB 공급자 switch (`DependencyInjection.cs` 30줄 + `MigrationAssemblies.cs`) | **반영됨**: `AddNeoDatabase<TodoDbContext>(db, MigrationAssemblies.ByConvention("Neo.Todo.Migrations"))` (패키지 `Neo.Data.Providers`) |
| 27 | 빈 `Neo.Todo.Domain` 프로젝트 (생성 엔티티는 Infrastructure 에 있다) | **반영됨**: `-NoSample` 이면 Domain 을 만들지 않는다 |
| 28 | 로컬 배포본이라 `clients/**/package.json` 의 tgz 경로 버전을 손으로 바꿨다 | **반영됨**: `update-neo.ps1` 이 `file:…/neoletsgitit-<패키지>-<버전>.tgz` 도 새 버전으로 (파일이 없으면 알려 준다) |

## 13. 프레임워크 새 기능으로 바꾸기 (0.1.0-local.1 → local.5)

§12 의 2~6번이 프레임워크에 들어간 뒤, 손코드를 생성 기능으로 바꿨다.

```powershell
./scripts/update-neo.ps1 -Version 0.1.0-local.5          # 로컬 피드라 clients/**/package.json 의 tgz 경로 버전은 손으로 바꿨다
# model/Todo/Todo.entity.xml 수정 (아래) → 손코드 삭제
./scripts/add-migration.ps1 -Service Todo -Name AddOwnerAndFilters
$env:NEO_UPDATE_OPENAPI = '1'; dotnet test tests/Services/Neo.Todo.Tests; Remove-Item Env:NEO_UPDATE_OPENAPI
cd clients; npm run generate -w @neo/todo-api
```

**모델** (`Todo.entity.xml`):

| 바꾼 것 | 효과 |
|---|---|
| 두 엔티티에 `owner_id string(450) owner="true"` (TodoList 는 id 6 — 5 는 예전에 지운 필드 번호라 `NEO3006`) | 사용자마다 따로. 남의 목록 · 할일은 404, 남의 목록에 할일 추가는 409 |
| `UX_TodoList_name` → `UX_TodoList_owner_id_name` (`owner_id,name`) | 목록 이름은 사람마다 겹치지 않게 (소유자 인덱스도 겸함) |
| `name` · `title` 에 `notBlank="true"` | 빈 문자열 · 공백만 → 400 (훅 삭제) |
| TodoItem `<List filter="list_id,is_done" sort="is_done,due_date,priority desc,created_time desc">` | `GET /api/todo/items?listId=&isDone=` (손코드 조회 · 엔드포인트 삭제) |

**지운 손코드** (C# 4개 파일 · 등록 1줄 · 메시지 2개): `Application/TodoValidation.cs`, `Application/TodoItemQueries.cs`, `Infrastructure/TodoItemRepository.cs`, `Web/Api/TodoListItemsApi.cs`, `ITodoItemQueries` DI 등록, `todo-app.{ko,en}.json` 의 메시지 (빈 파일로 둠). `Program.cs` 는 `MapTodoListApi(); MapTodoItemApi();` 만.

**화면**:
- `packages/todo-api/orval.config.ts` 에 `headers: true` (#12 — 업데이트 스크립트가 안 바꾼다)
- 목록: `useGetTodoListItems(listId, { done })` → `useGetTodoItems({ listId, isDone })`
- If-Match: 앱의 `ifMatch` · `isConflict` 삭제 → `@neo/client` 의 `updateTodoItem(id, body, { "If-Match": ifMatch(v) })` · `isVersionMismatch`
- 우선순위: 숫자 `1` · `2` → `TodoPriority.Normal` · `TodoPriority.High`

**알아 둘 것**:
- 마이그레이션은 기존 행의 `owner_id` 를 빈 문자열로 채운다 → **아무에게도 안 보인다**. 개발 DB 는 회원이 하나라 그 회원에게 넘겼다 (`update "TodoList"/"TodoItem" set owner_id = (그 회원 Id) where owner_id = ''`). 운영 DB 라면 마이그레이션에 넘길 규칙을 직접 넣어야 한다
- 생성 정렬은 엔진의 NULL 정렬을 따른다: 마감일 없는 할일이 PostgreSQL 에서는 뒤, SQL Server · MySQL · SQLite(테스트)에서는 앞. 손코드 때는 `DueDate == null` 로 언제나 뒤였다
- 없는 목록의 할일 조회는 손코드 때 404 였지만 이제 빈 목록 (거르기일 뿐이므로)
- 테스트: 7개 (사용자 분리 테스트 추가, 목록 조회는 `?listId=&isDone=` 로)

## 14. 0.1.0-local.7 로 바꾸기 (§12 의 14~28)

```powershell
./scripts/update-neo.ps1 -Version 0.1.0-local.7    # 한 번 더 돌린다 — 처음 돌 때 스크립트 자신이 새 판으로 바뀌고, 둘째에 tgz 경로까지 바꾼다
# 모델 · 손코드 수정 (아래). 테이블은 그대로라 마이그레이션 없음
$env:NEO_UPDATE_OPENAPI = '1'; dotnet test tests/Services/Neo.Todo.Tests; Remove-Item Env:NEO_UPDATE_OPENAPI
cd clients; npm run generate -w @neo/todo-api
```

**모델**:

| 바꾼 것 | 효과 |
|---|---|
| TodoList `<List … options="name">` | `GET /api/todo/lists/options` → `[{ listId, name }]` |
| TodoItem `filter="list_id:exists,is_done"` | 없는 · 남의 목록으로 거르면 404 |
| TodoItem `sort="is_done,due_date nulls last,…"` | 마감일 없는 할일이 모든 엔진에서 뒤 (손코드 때와 같게) |

**서버 손코드**:
- `Infrastructure/DependencyInjection.cs`: 공급자 switch · `Require` → `AddNeoDatabase`, `MigrationAssemblies.cs` 삭제, csproj 의 `Neo.Data.SqlServer` … 5개 → `Neo.Data.Providers` (`Directory.Packages.props` 에도 추가)
- 시드 삭제 → 가입 훅 `Infrastructure/CreateDefaultTodoList.cs` (`AddScoped<INeoUserCreatedHandler, CreateDefaultTodoList>()`) — 가입하면 그 회원의 "할일" 목록. `appsettings.json` 의 `Seed` 는 이제 쓰지 않는다
- 빈 `Neo.Todo.Domain` 프로젝트 삭제 (솔루션 · Application 참조)

**화면**:
- 할일 화면: 목록 드롭다운 `useGetTodoLists({ size: 100 })` → `useGetTodoListOptions()`
- 두 화면의 412 `intercept` → `onVersionMismatch: () => …refetch()`, 앱 메시지 `app.todo.conflict` 삭제 (프레임워크 문구)

**테스트**: 9개 — 가입하면 기본 목록, options (이름순 · 내 목록만), 없는 · 남의 목록 거르기 404, 정렬 `["soon", "later", "no due", "finished"]`
