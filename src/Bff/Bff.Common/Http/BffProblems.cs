using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Common.Http;

public static class BffProblems
{
    public const string CodeKey = "code";

    public const string DownstreamUnavailable = "downstream.unavailable";
    public const string DownstreamTimeout = "downstream.timeout";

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

    public static IServiceCollection AddBffProblems(this IServiceCollection services)
        => services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
            context.ProblemDetails.Extensions.TryAdd(CodeKey, CodeFor(status));
            context.ProblemDetails.Extensions.Remove("exception");
        });
}
