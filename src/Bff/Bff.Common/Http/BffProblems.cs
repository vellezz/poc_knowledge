using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Common.Http;

/// <summary>
/// Kody problemów (<c>application/problem+json</c> z <c>code</c>), które BFF wystawia sam: niedostępny serwis, przekroczony
/// czas, błędy własnego uwierzytelnienia, trasowania i odczytu żądania. Problemy serwisu przechodzą bez zmian.
/// </summary>
public static class BffProblems
{
    public const string CodeKey = "code";

    public const string DownstreamUnavailable = "downstream.unavailable";
    public const string DownstreamTimeout = "downstream.timeout";

    /// <summary>Kod dla statusu problemu BFF-a (401 z uwierzytelnienia, 404 z trasowania, 503/504 serwisu …).</summary>
    public static string CodeFor(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "bad_request",
        StatusCodes.Status401Unauthorized => "unauthorized",
        StatusCodes.Status403Forbidden => "forbidden",
        StatusCodes.Status404NotFound => "not_found",
        StatusCodes.Status405MethodNotAllowed => "method_not_allowed",
        StatusCodes.Status413PayloadTooLarge => "payload_too_large",
        StatusCodes.Status415UnsupportedMediaType => "unsupported_media_type",
        StatusCodes.Status503ServiceUnavailable => DownstreamUnavailable,
        StatusCodes.Status504GatewayTimeout => DownstreamTimeout,
        >= 500 => "internal_error",
        _ => "http_" + status,
    };

    /// <summary>Każdy problem BFF-a (także z middleware i strony kodów statusu) dostaje <c>code</c>; szczegóły wyjątków nie wychodzą.</summary>
    public static IServiceCollection AddBffProblems(this IServiceCollection services)
        => services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
            context.ProblemDetails.Extensions.TryAdd(CodeKey, CodeFor(status));
            context.ProblemDetails.Extensions.Remove("exception");
        });
}
