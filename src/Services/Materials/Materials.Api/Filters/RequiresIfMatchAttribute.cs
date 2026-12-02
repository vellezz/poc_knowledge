using Materials.Api.Http;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Materials.Api.Filters;

[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresIfMatchAttribute : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (IfMatch.TryEstablish(context.HttpContext) is { } problem)
        {
            context.Result = new HttpResultAction(problem);
            return;
        }

        await next();
    }
}
