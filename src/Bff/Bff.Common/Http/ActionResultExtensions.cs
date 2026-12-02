using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Polly.Timeout;
using Refit;

namespace Bff.Common.Http;

public static class ActionResultExtensions
{
    private static readonly string[] RelayedHeaders = [HeaderNames.ETag, HeaderNames.RetryAfter, HeaderNames.WWWAuthenticate];

    public static IActionResult ToActionResult<T>(this ControllerBase controller, IApiResponse<T> response)
        => response.IsSuccessful
            ? Relay(controller, response, new ObjectResult(response.Content) { StatusCode = (int)response.StatusCode! })
            : controller.ToActionResult((IApiResponse)response);

    public static IActionResult ToActionResult(this ControllerBase controller, IApiResponse response)
    {
        if (!response.IsReceived)
            return controller.Problem(statusCode: response.Error?.InnerException is TimeoutRejectedException
                ? StatusCodes.Status504GatewayTimeout
                : StatusCodes.Status503ServiceUnavailable);

        if (response.IsSuccessful)
            return Relay(controller, response, new StatusCodeResult((int)response.StatusCode!));

        var error = response.Error as ApiException;
        return Relay(controller, response, new ContentResult
        {
            StatusCode = (int)response.StatusCode!,
            Content = error?.Content,
            ContentType = error?.ContentHeaders?.ContentType?.ToString(),
        });
    }

    public static IActionResult ToActionResultWithETag<T>(this ControllerBase controller, IApiResponse<T> response)
    {
        if (!response.IsSuccessful)
            return controller.ToActionResult(response);

        var json = controller.HttpContext.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        var body = JsonSerializer.SerializeToUtf8Bytes(response.Content, json);
        controller.Response.Headers.CacheControl = "private, no-cache";
        controller.Response.Headers.Vary = "Accept-Language, Authorization";
        var etag = $"\"{Convert.ToHexStringLower(SHA256.HashData(body).AsSpan(0, 16))}\"";
        return new FileContentResult(body, "application/json; charset=utf-8") { EntityTag = new EntityTagHeaderValue(etag) };
    }

    private static IActionResult Relay(ControllerBase controller, IApiResponse response, IActionResult result)
    {
        foreach (var name in RelayedHeaders)
        {
            if (response.Headers?.TryGetValues(name, out var values) == true)
                controller.Response.Headers[name] = values.ToArray();
        }

        if (BffLocation(controller.Request.Path.Value ?? "", response) is { } location)
            controller.Response.Headers.Location = location;

        return result;
    }

    private static string? BffLocation(string bffPath, IApiResponse response)
    {
        var location = response.Headers?.Location?.OriginalString;
        var servicePath = response.RequestMessage?.RequestUri?.AbsolutePath;
        if (location is null || servicePath is null)
            return null;

        var common = 0;
        while (common < servicePath.Length && common < bffPath.Length && servicePath[^(common + 1)] == bffPath[^(common + 1)])
            common++;
        while (common > 0 && servicePath[^common] != '/')
            common--;

        var servicePrefix = servicePath[..^common];
        return location.StartsWith(servicePrefix + "/", StringComparison.Ordinal) || location == servicePrefix
            ? bffPath[..^common] + location[servicePrefix.Length..]
            : null;
    }
}
