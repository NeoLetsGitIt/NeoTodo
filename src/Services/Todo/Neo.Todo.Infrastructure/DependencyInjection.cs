using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Neo.Data;
using Neo.Data.EntityFramework;
using Neo.Identity;
using Neo.Infrastructure;
using Neo.Infrastructure.RabbitMQ;
using Neo.Infrastructure.Redis;
using Neo.Infrastructure.Smtp;
using Neo.Todo.Application;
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
        // DB 공급자 선택 (Neo.Data.Providers): 마이그레이션은 공급자마다 Neo.Todo.Migrations.<엔진> 어셈블리
        var db = configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
        services.AddNeoDatabase<TodoDbContext>(db, MigrationAssemblies.ByConvention("Neo.Todo.Migrations"));

        services.AddNeoIdentity<NeoUser, TodoDbContext>(configuration);

        // model/Todo 에서 생성한 EF 저장소 — 위의 TodoDbContext 를 쓴다 (생성한 엔티티 구성은 DbContext 가 이 어셈블리에서 찾는다).
        // 테이블은 EF 마이그레이션 (Neo.Todo.Migrations.*) 이 만든다.
        services.AddTodoGeneratedInfrastructure();

        // 가입하면 그 회원의 첫 목록("할일")을 만든다 — 소유자 엔티티라 앱 시작 시드로는 넣을 수 없다
        services.AddScoped<INeoUserCreatedHandler, CreateDefaultTodoList>();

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

    /// <summary>DB 생성/마이그레이션과 역할을 준비한다 (회원별 첫 목록은 가입 훅 <see cref="CreateDefaultTodoList"/>).</summary>
    public static async Task InitializeTodoAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var db = services.GetRequiredService<DatabaseOptions>();
        await services.InitializeNeoDatabaseAsync<TodoDbContext>(db.InitializeMode, cancellationToken);
        await services.EnsureRolesAsync("Admin");
    }
}
