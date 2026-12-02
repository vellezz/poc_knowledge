using Microsoft.AspNetCore.Mvc.Filters;

namespace Materials.Api.Http;

[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresIfMatchAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
{
    public int Order => FilterOrder.IfMatch;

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
