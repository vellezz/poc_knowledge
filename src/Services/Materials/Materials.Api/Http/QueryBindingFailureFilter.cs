using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Materials.Api.Http;

public sealed class QueryBindingFailureFilter : IActionFilter, IOrderedFilter
{
    private static readonly object ItemKey = new();

    public int Order => FilterOrder.QueryBinding;

    public static void MarkFailed(HttpContext http) => http.Items[ItemKey] = true;

    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.HttpContext.Items.ContainsKey(ItemKey))
            context.Result = new StatusCodeResult(StatusCodes.Status400BadRequest);
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
