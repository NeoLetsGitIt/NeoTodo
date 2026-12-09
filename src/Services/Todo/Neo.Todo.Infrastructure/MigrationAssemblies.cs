namespace Neo.Todo.Infrastructure;

/// <summary>공급자별 마이그레이션 어셈블리 이름 (EF Core 는 공급자마다 마이그레이션을 따로 둔다).</summary>
public static class MigrationAssemblies
{
    public const string SqlServer = "Neo.Todo.Migrations.SqlServer";
    public const string MariaDb = "Neo.Todo.Migrations.MariaDb";
    public const string PostgreSql = "Neo.Todo.Migrations.PostgreSql";
    public const string MySql = "Neo.Todo.Migrations.MySql";
}
