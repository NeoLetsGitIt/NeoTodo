using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Neo.Core.Paging;
using Neo.Identity.Contracts;
using Neo.Todo.Contracts;

namespace Neo.Todo.Tests;

/// <summary>테스트 클래스마다 독립된 SQLite 메모리 DB 를 쓴다 (병렬 실행 시 충돌 방지). 생성 EF 저장소가 그대로 돈다.</summary>
public sealed class TodoFactory : WebApplicationFactory<Program>
{
    // WebApplicationFactory 는 Development 환경으로 돈다 — appsettings.Development.json 의 개발 DB(PostgreSQL) 대신 메모리 DB 로 고정한다.
    protected override void ConfigureWebHost(IWebHostBuilder builder)
        => builder
            .UseSetting("Neo:Database:Provider", "SqliteMemory")
            .UseSetting("Neo:Database:InitializeMode", "EnsureCreated")
            .UseSetting("Neo:Database:DatabaseName", "todo-test-" + Guid.NewGuid().ToString("N"));
}

/// <summary>할일 API (생성 CRUD · 소유자 · 목록 거르기 · notBlank) 를 실제 파이프라인으로 검증한다.</summary>
public class TodoApiTests : IClassFixture<TodoFactory>
{
    private const string Password = "Passw0rd!";
    private readonly TodoFactory _factory;

    public TodoApiTests(TodoFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> LoggedInClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@neo.test";
        await client.PostAsJsonAsync("/" + AccountRoutes.Register, new RegisterRequest { Email = email, Password = Password });
        var token = await (await client.PostAsJsonAsync("/" + AccountRoutes.Token, new LoginRequest { Email = email, Password = Password }))
            .Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    private static async Task<TodoListDto> CreateListAsync(HttpClient client, string? name = null)
    {
        var response = await client.PostAsJsonAsync("/" + TodoRoutes.TodoLists, new SaveTodoListRequest { Name = name ?? $"list-{Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TodoListDto>())!;
    }

    private static async Task<TodoItemDto> CreateItemAsync(HttpClient client, int listId, string title, DateOnly? due = null, bool done = false)
    {
        var response = await client.PostAsJsonAsync("/" + TodoRoutes.TodoItems,
            new SaveTodoItemRequest { ListId = listId, Title = title, DueDate = due, Priority = TodoPriority.Normal, IsDone = done });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TodoItemDto>())!;
    }

    [Fact]
    public async Task Everything_requires_login()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/" + TodoRoutes.TodoLists)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/" + TodoRoutes.TodoItems)).StatusCode);
    }

    [Fact]
    public async Task Blank_names_are_rejected_by_request_validation()   // notBlank="true"
    {
        var client = await LoggedInClientAsync();
        var list = await CreateListAsync(client);

        var blankList = await client.PostAsJsonAsync("/" + TodoRoutes.TodoLists, new SaveTodoListRequest { Name = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, blankList.StatusCode);

        var blankItem = await client.PostAsJsonAsync("/" + TodoRoutes.TodoItems, new SaveTodoItemRequest { ListId = list.ListId, Title = "" });
        Assert.Equal(HttpStatusCode.BadRequest, blankItem.StatusCode);
        Assert.Contains("title", await blankItem.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Duplicate_list_name_and_unknown_list_are_conflicts()
    {
        var client = await LoggedInClientAsync();
        var list = await CreateListAsync(client);

        var duplicate = await client.PostAsJsonAsync("/" + TodoRoutes.TodoLists, new SaveTodoListRequest { Name = list.Name });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);   // UX_TodoList_owner_id_name

        var orphan = await client.PostAsJsonAsync("/" + TodoRoutes.TodoItems, new SaveTodoItemRequest { ListId = 999_999, Title = "x" });
        Assert.Equal(HttpStatusCode.Conflict, orphan.StatusCode);      // FK_TodoItem_TodoList
    }

    [Fact]
    public async Task List_items_are_filtered_and_ordered_open_first_then_by_due_date()
    {
        var client = await LoggedInClientAsync();
        var list = await CreateListAsync(client);
        var other = await CreateListAsync(client);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await CreateItemAsync(client, list.ListId, "no due");
        await CreateItemAsync(client, list.ListId, "later", today.AddDays(5));
        await CreateItemAsync(client, list.ListId, "soon", today.AddDays(1));
        await CreateItemAsync(client, list.ListId, "finished", today, done: true);
        await CreateItemAsync(client, other.ListId, "elsewhere");

        // <List filter="list_id:exists,is_done" sort="…due_date nulls last…"> → ?listId=&isDone=. 마감일 없는 할일은 모든 엔진에서 뒤
        var all = await client.GetFromJsonAsync<PagedResult<TodoItemDto>>($"/{TodoRoutes.TodoItems}?listId={list.ListId}");
        Assert.Equal(["soon", "later", "no due", "finished"], all!.Items.Select(i => i.Title));

        var open = await client.GetFromJsonAsync<PagedResult<TodoItemDto>>($"/{TodoRoutes.TodoItems}?listId={list.ListId}&isDone=false");
        Assert.Equal(3, open!.TotalCount);

        var everything = await client.GetFromJsonAsync<PagedResult<TodoItemDto>>("/" + TodoRoutes.TodoItems);
        Assert.Equal(5, everything!.TotalCount);   // 거르지 않으면 내 할일 전부

        // 없는 목록으로 거르면 빈 목록이 아니라 404 (exists)
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/{TodoRoutes.TodoItems}?listId=999999")).StatusCode);
    }

    [Fact]
    public async Task Signing_up_creates_a_default_list()   // 가입 훅 CreateDefaultTodoList
    {
        var client = await LoggedInClientAsync();

        var lists = await client.GetFromJsonAsync<PagedResult<TodoListDto>>("/" + TodoRoutes.TodoLists);
        Assert.Equal(["할일"], lists!.Items.Select(l => l.Name));
    }

    [Fact]
    public async Task List_options_return_keys_and_names_for_the_dropdown()   // <List options="name">
    {
        var client = await LoggedInClientAsync();
        var work = await CreateListAsync(client, "업무");
        var other = await LoggedInClientAsync();
        await CreateListAsync(other, "남의 목록");

        var options = (await client.GetFromJsonAsync<List<TodoListOption>>($"/{TodoRoutes.TodoLists}/options"))!;
        Assert.Equal(["업무", "할일"], options.Select(o => o.Name));   // 이름순, 내 목록만
        Assert.Contains(options, o => o.ListId == work.ListId);
    }

    [Fact]
    public async Task Completing_an_item_uses_etag_and_deleting_a_list_removes_its_items()
    {
        var client = await LoggedInClientAsync();
        var list = await CreateListAsync(client);
        var item = await CreateItemAsync(client, list.ListId, "buy milk");

        // 완료 표시: 조회 → 요청으로 바꿔 IsDone = true → If-Match 로 저장
        var get = await client.GetAsync("/" + TodoRoutes.TodoItem(item.ItemId));
        var etag = get.Headers.ETag!.ToString();
        var request = SaveTodoItemRequest.From((await get.Content.ReadFromJsonAsync<TodoItemDto>())!);
        request.IsDone = true;
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Put, TodoRoutes.TodoItem(item.ItemId), etag, request)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await SendAsync(client, HttpMethod.Put, TodoRoutes.TodoItem(item.ItemId), etag, request)).StatusCode);

        // 목록 삭제 → 할일도 함께 (onDelete="cascade")
        var listEtag = (await client.GetAsync("/" + TodoRoutes.TodoList(list.ListId))).Headers.ETag!.ToString();
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, TodoRoutes.TodoList(list.ListId), listEtag)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/" + TodoRoutes.TodoItem(item.ItemId))).StatusCode);
    }

    [Fact]
    public async Task Each_user_sees_and_changes_only_their_own_data()   // owner="true"
    {
        var alice = await LoggedInClientAsync();
        var bob = await LoggedInClientAsync();
        var list = await CreateListAsync(alice, "업무");
        var item = await CreateItemAsync(alice, list.ListId, "보고서");

        // 목록 이름은 사람마다 따로 — 같은 이름도 된다
        await CreateListAsync(bob, "업무");

        var bobLists = await bob.GetFromJsonAsync<PagedResult<TodoListDto>>("/" + TodoRoutes.TodoLists);
        Assert.DoesNotContain(bobLists!.Items, l => l.ListId == list.ListId);
        // 남의 목록으로 거르기도 없는 목록과 같다 (404)
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/{TodoRoutes.TodoItems}?listId={list.ListId}")).StatusCode);

        // 남의 행은 없는 행과 같다 (404), 남의 목록에 할일을 붙이면 409
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync("/" + TodoRoutes.TodoItem(item.ItemId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync("/" + TodoRoutes.TodoList(list.ListId))).StatusCode);
        var intrude = await bob.PostAsJsonAsync("/" + TodoRoutes.TodoItems, new SaveTodoItemRequest { ListId = list.ListId, Title = "끼어들기" });
        Assert.Equal(HttpStatusCode.Conflict, intrude.StatusCode);
        var delete = await SendAsync(bob, HttpMethod.Delete, TodoRoutes.TodoList(list.ListId), $"\"{list.RowVersion}\"");
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync("/" + TodoRoutes.TodoItem(item.ItemId))).StatusCode);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string route, string etag, object? body = null)
    {
        var message = new HttpRequestMessage(method, "/" + route);
        if (body is not null) message.Content = JsonContent.Create(body);
        message.Headers.TryAddWithoutValidation("If-Match", etag);
        return client.SendAsync(message);
    }
}
