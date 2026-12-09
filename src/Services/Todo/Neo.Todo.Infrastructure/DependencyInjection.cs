using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Neo.Data;
using Neo.Data.EntityFramework;
using Neo.Data.InMemory;
using Neo.Data.MariaDB;
using Neo.Data.MySql;
using Neo.Data.PostgreSql;
using Neo.Data.SqlServer;
using Neo.Identity;
using Neo.Infrastructure;
using Neo.Infrastructure.RabbitMQ;
using Neo.Infrastructure.Redis;
using Neo.Infrastructure.Smtp;
using Neo.Todo.Application;
using Neo.Todo.Contracts;
using Neo.Core.Paging;
using Neo.Todo.Infrastructure.Persistence;

namespace Neo.Todo.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// 저장소와 외부 서비스를 설정에 따라 연결한다 (Heroes 서비스와 같은 규칙).
    /// Neo:Database(SqlServer / MariaDb / PostgreSql / MySql / SqliteMemory), Neo:Redis, Neo:RabbitMq, Neo:Smtp — 섹션이 없으면 개발용 기본 구현.
    /// </summary>
    public static IServiceCollection AddTodoInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var db = configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
        services.AddSingleton(db);

        switch (db.Provider)
        {
            case DbProvider.SqlServer:
                services.AddNeoSqlServer<TodoDbContext>(Require(db), b => b.MigrationsAssembly(MigrationAssemblies.SqlServer));
                break;
            case DbProvider.MariaDb:
                services.AddNeoMariaDb<TodoDbContext>(Require(db), db.ServerVersion ?? "10.11", b => b.MigrationsAssembly(MigrationAssemblies.MariaDb));
                break;
            case DbProvider.PostgreSql:
                services.AddNeoPostgreSql<TodoDbContext>(Require(db), b => b.MigrationsAssembly(MigrationAssemblies.PostgreSql));
                break;
            case DbProvider.MySql:
                services.AddNeoMySql<TodoDbContext>(Require(db), db.ServerVersion ?? "8.4", b => b.MigrationsAssembly(MigrationAssemblies.MySql));
                break;
            case DbProvider.SqliteMemory:
                services.AddNeoSqliteMemory<TodoDbContext>(db.DatabaseName);
                break;
            default:
                throw new NotSupportedException($"회원 기능(EF Core) 때문에 {db.Provider} 공급자는 지원하지 않습니다.");
        }

        services.AddNeoIdentity<NeoUser, TodoDbContext>(configuration);

        // model/Todo 에서 생성한 EF 저장소 — 위의 TodoDbContext 를 쓴다 (생성한 엔티티 구성은 DbContext 가 이 어셈블리에서 찾는다).
        // 테이블은 EF 마이그레이션 (Neo.Todo.Migrations.*) 이 만든다.
        services.AddTodoGeneratedInfrastructure();

        var handlers = typeof(Application.DependencyInjection).Assembly;
        services.AddNeoInfrastructure(handlerAssemblies: handlers);

        if (configuration.GetSection(RedisOptions.SectionName).Exists())
            services.AddNeoRedis(o => configuration.GetSection(RedisOptions.SectionName).Bind(o));

        if (configuration.GetSection(RabbitMqOptions.SectionName).Exists())
            services.AddNeoRabbitMq(o => configuration.GetSection(RabbitMqOptions.SectionName).Bind(o), handlers);

        if (configuration.GetSection(SmtpOptions.SectionName).Exists())
            services.AddNeoSmtpEmail(o => configuration.GetSection(SmtpOptions.SectionName).Bind(o));

        return services;
    }

    /// <summary>DB 생성/마이그레이션, 역할, 첫 목록(Seed)을 준비한다.</summary>
    public static async Task InitializeTodoAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var db = services.GetRequiredService<DatabaseOptions>();
        await services.InitializeNeoDatabaseAsync<TodoDbContext>(db.InitializeMode, cancellationToken);
        await services.EnsureRolesAsync("Admin");

        if (!db.Seed) return;

        await using var scope = services.CreateAsyncScope();
        var lists = scope.ServiceProvider.GetRequiredService<ITodoListRepository>();
        var existing = await lists.ListAsync(null, new PageRequest(1, 1), cancellationToken: cancellationToken);
        if (existing.IsSuccess && existing.Value.TotalCount > 0) return;

        await lists.InsertAsync(new SaveTodoListRequest { Name = "할일" }, cancellationToken: cancellationToken);
    }

    private static string Require(DatabaseOptions db)
        => string.IsNullOrWhiteSpace(db.ConnectionString)
            ? throw new InvalidOperationException($"{DatabaseOptions.SectionName}:ConnectionString 이 필요합니다 ({db.Provider}).")
            : db.ConnectionString;
}
