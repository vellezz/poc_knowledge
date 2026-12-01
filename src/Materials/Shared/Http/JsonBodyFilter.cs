using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Materials.Shared.Http;

/// <summary>
/// Ciało JSON jak w minimal API, przed wiązaniem: typ treści inny niż JSON (<c>application/json</c> albo
/// <c>*+json</c>) — podany jawnie albo brakujący przy niepustym ciele — to 415, także przy pustym ciele; brak ciała przy
/// ciele wymaganym to 400, przy opcjonalnym (<see cref="EmptyBodyBehavior.Allow"/>) — <c>null</c>. Treść problemu dopisuje middleware stron statusu.
/// <para>
/// Ciało jest opcjonalne wyłącznie przez jawne <c>[FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)]</c>; sam typ
/// nullowalny (<c>T?</c>) go nie zwalnia — inaczej niż w minimal API, gdzie <c>T?</c> wystarczało. Dlatego każdy
/// nullowalny parametr ciała ma deklarować <c>Allow</c> (pilnuje tego <c>ApiStyleTests</c>).
/// </para>
/// </summary>
public sealed class JsonBodyFilter : IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var body = context.ActionDescriptor.Parameters.FirstOrDefault(p => p.BindingInfo?.BindingSource == BindingSource.Body);
        if (body is null)
            return;

        var http = context.HttpContext;
        var hasBody = http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true;
        if ((hasBody || !string.IsNullOrEmpty(http.Request.ContentType)) && !http.Request.HasJsonContentType())
        {
            context.Result = new StatusCodeResult(StatusCodes.Status415UnsupportedMediaType);
        }
        else if (!hasBody && body.BindingInfo!.EmptyBodyBehavior != EmptyBodyBehavior.Allow)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status400BadRequest);
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
