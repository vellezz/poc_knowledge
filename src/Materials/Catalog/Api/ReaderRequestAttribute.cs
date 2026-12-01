using Materials.Shared.Http;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Materials.Catalog.Api;

/// <summary>
/// Filtr akcji czytelnika: ustala <see cref="RequestContext"/> po wiązaniu żądania, a zła lub brakująca wartość kończy
/// żądanie problemem, zanim akcja zawoła handler. Działa po filtrze <c>ActivityUserRequest</c>, gdy oba są użyte.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class ReaderRequestAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
{
    public int Order => FilterOrder.ReaderContext;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (RequestContext.TryEstablish(context.HttpContext) is { } problem)
        {
            context.Result = new HttpResultAction(problem);
            return;
        }

        await next();
    }
}
