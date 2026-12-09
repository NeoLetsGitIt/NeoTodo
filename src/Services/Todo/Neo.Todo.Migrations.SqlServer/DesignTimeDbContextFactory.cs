using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Neo.Todo.Infrastructure.Persistence;

namespace Neo.Todo.Migrations.SqlServer;

/// <summary>`dotnet ef` 가 마이그레이션을 만들 때 쓰는 팩터리 (생성에는 DB 연결이 필요 없다).</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TodoDbContext>
{
    public TodoDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TodoDbContext>()
            .UseSqlServer("Server=localhost;Database=NeoTodo;Integrated Security=True;TrustServerCertificate=True", b => b.MigrationsAssembly(typeof(DesignTimeDbContextFactory).Assembly.GetName().Name))
            .Options;
        return new TodoDbContext(options);
    }
}
