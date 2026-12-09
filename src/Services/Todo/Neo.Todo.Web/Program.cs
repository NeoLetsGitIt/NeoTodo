using Neo.Data;
using Neo.Identity;
using Neo.Observability;
using Neo.Todo.Application;
using Neo.Todo.Infrastructure;
using Neo.Todo.Web;
using Neo.Web;

var builder = WebApplication.CreateBuilder(args);

// 1) 공통: 로그/추적/메트릭 → 웹 기본 구성 (ProblemDetails, 다국어, Swagger, 인증)
builder.AddNeoObservability();
builder.AddNeoWeb(o => o.ErrorPagePath = null);   // 서버에 오류 화면이 없다 — 모든 예외를 ProblemDetails 로

// 3) 서비스 계층
builder.Services.AddTodoApplication();
builder.Services.AddTodoInfrastructure(builder.Configuration);

var app = builder.Build();

// 마이그레이션 전용 실행 (쿠버네티스 Job, 배포 스크립트): DB 스키마를 올리고 종료한다.
if (args.Contains("--migrate-only"))
{
    app.Services.GetRequiredService<DatabaseOptions>().InitializeMode = DatabaseInitializeMode.Migrate;
    await app.Services.InitializeTodoAsync();
    return;
}

await app.Services.InitializeTodoAsync();

app.UseNeoRequestLogging();
app.UseNeoWeb();

app.MapNeoAccountEndpoints();   // /api/account/* (쿠키 로그인·JWT 발급·회원 가입 …)
app.MapTodoListApi();                       // /api/todo/lists — model/Todo 에서 생성 (Generated/)
app.MapTodoItemApi();                       // /api/todo/items?listId=&isDone= — 생성 (목록 거르기: Todo.entity.xml 의 <List filter>)
app.MapNeoSpa("app");           // /app/* — React 화면 (clients/apps/todo-web 빌드 결과)
app.MapGet("/", () => Results.Redirect("/app/")).ExcludeFromDescription();

app.Run();

/// <summary>통합 테스트(WebApplicationFactory)용.</summary>
public partial class Program;
