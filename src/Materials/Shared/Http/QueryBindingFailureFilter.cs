using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Materials.Shared.Http;

/// <summary>
/// Błąd wiązania parametru zapytania lub trasy kończy żądanie 400 (treść <c>bad_request</c> dopisuje middleware stron
/// statusu) dopiero po filtrach tożsamości i kontekstu czytelnika — tak jak w minimal API, gdzie filtry endpointu
/// działały mimo nieudanego parsowania parametru. Błąd ciała jest wcześniej (stan modelu, 400 przed filtrami).
/// </summary>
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
