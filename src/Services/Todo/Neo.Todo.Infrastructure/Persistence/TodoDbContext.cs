using Microsoft.EntityFrameworkCore;
using Neo.Identity;

namespace Neo.Todo.Infrastructure.Persistence;

/// <summary>
/// 회원(AspNet* 테이블) + 할일 데이터를 한 DB 에 둔다.
/// 할일 테이블 구성은 model/Todo 에서 생성한 Generated/*Entity.g.cs 를 NeoIdentityDbContext 가 이 어셈블리에서 찾아 적용한다.
/// </summary>
public sealed class TodoDbContext : NeoIdentityDbContext<NeoUser>
{
    public TodoDbContext(DbContextOptions<TodoDbContext> options) : base(options)
    {
    }
}
