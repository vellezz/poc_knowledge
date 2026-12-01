using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Experience.Shared.Http;

/// <summary>
/// Problemy (<c>application/problem+json</c> z <c>code</c>), które BFF wystawia sam. Problemy serwisu przechodzą bez
/// zmian (<see cref="DownstreamResult"/>); tu są tylko kody BFF-a: niedostępny serwis, przekroczony czas, błędy
/// własnego uwierzytelnienia i trasowania oraz nieczytelna wartość zapytania, której nie da się przekazać dalej.
/// </summary>
public static class BffProblems
{
    public const string CodeKey = "code";
    public const string ProblemContentType = "application/problem+json";

    public const string DownstreamUnavailable = "downstream.unavailable";
    public const string DownstreamTimeout = "downstream.timeout";
    public const string DownstreamResponseTooLarge = "downstream.response_too_large";
    public const string BadRequest = "bad_request";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string MethodNotAllowed = "method_not_allowed";
    public const string InternalError = "internal_error";
    public const string PayloadTooLarge = "payload_too_large";
    public const string UnsupportedMediaType = "unsupported_media_type";

    /// <summary>Problem z kodem jako wynik akcji MVC.</summary>
    public static IActionResult Result(int status, string code, string detail)
    {
        var problem = new ProblemDetails { Status = status, Detail = detail };
        problem.Extensions[CodeKey] = code;
        var result = new ObjectResult(problem) { StatusCode = status };
        result.ContentTypes.Add(ProblemContentType);
        return result;
    }

    /// <summary>Kod dla statusu, gdy problem nie niesie własnego (401 z uwierzytelnienia, 404 z trasowania, 500 …).</summary>
    public static string DefaultCode(int status) => status switch
    {
        StatusCodes.Status400BadRequest => BadRequest,
        StatusCodes.Status401Unauthorized => Unauthorized,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => NotFound,
        StatusCodes.Status405MethodNotAllowed => MethodNotAllowed,
        StatusCodes.Status413PayloadTooLarge => PayloadTooLarge,
        StatusCodes.Status415UnsupportedMediaType => UnsupportedMediaType,
        StatusCodes.Status503ServiceUnavailable => DownstreamUnavailable,
        StatusCodes.Status504GatewayTimeout => DownstreamTimeout,
        >= 500 => InternalError,
        _ => "http_" + status,
    };

    /// <summary>Każdy problem BFF-a (także z middleware i strony kodów statusu) dostaje <c>code</c>; szczegóły wyjątków nie wychodzą.</summary>
    public static IServiceCollection AddBffProblems(this IServiceCollection services)
        => services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
            context.ProblemDetails.Extensions.TryAdd(CodeKey, DefaultCode(status));
            context.ProblemDetails.Extensions.Remove("exception");
        });
}
