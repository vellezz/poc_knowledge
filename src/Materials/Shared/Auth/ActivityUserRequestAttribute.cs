using Materials.Shared.Http;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Materials.Shared.Auth;

/// <summary>
/// Filtr akcji <c>/v1/me</c>: ustala <see cref="ActivityUser"/> po wiązaniu żądania, a token bez użytkownika kończy
/// żądanie problemem 401, zanim akcja zawoła handler.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class ActivityUserRequestAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
{
    public int Order => FilterOrder.ActivityUser;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (ActivityUser.TryEstablish(context.HttpContext) is { } problem)
        {
            context.Result = new HttpResultAction(problem);
            return;
        }

        await next();
    }
}
