using Neo.Identity;
using Neo.Todo.Application;
using Neo.Todo.Contracts;

namespace Neo.Todo.Infrastructure;

/// <summary>
/// 가입 훅: 새 회원에게 첫 목록 "할일" 을 만든다.
/// 새 회원의 소유자 범위 안에서 불리므로 생성 저장소가 그 회원의 목록으로 넣는다.
/// </summary>
internal sealed class CreateDefaultTodoList(ITodoListRepository lists) : INeoUserCreatedHandler
{
    public const string DefaultName = "할일";

    public async Task OnUserCreatedAsync(NeoUserCreated user, CancellationToken cancellationToken)
        => await lists.InsertAsync(new SaveTodoListRequest { Name = DefaultName }, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
}
