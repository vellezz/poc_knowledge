using Microsoft.AspNetCore.Mvc.Filters;

namespace Materials.Shared.Http;

/// <summary>
/// Filtr zapisu chronionego przed równoczesną edycją: po wiązaniu ciała (błąd ciała to wcześniej 400) wymaga nagłówka
/// <c>If-Match</c> — brak to 428 <c>if_match_required</c>, nieczytelna wartość to 400 <c>invalid_if_match</c>.
/// Akcja czyta wartość przez <see cref="IfMatch.RowVersion"/>.
/// </summary>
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
