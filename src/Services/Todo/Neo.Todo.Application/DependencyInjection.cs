using Microsoft.Extensions.DependencyInjection;
using Neo.Business;
using Neo.Core.Localization;

namespace Neo.Todo.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTodoApplication(this IServiceCollection services)
    {
        NeoText.AddEmbedded(typeof(DependencyInjection).Assembly); // 서비스 메시지 카탈로그 (ko, en)
        services.AddTodoGeneratedApplication();   // model/Todo 에서 생성한 서비스 (Generated/)
        return services.AddNeoBusiness(typeof(DependencyInjection).Assembly);
    }
}
