using System.Text.Json.Serialization;
using Materials.Domain.BuildingBlocks;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

/// <summary>Pozycja listy <c>errors</c> w problemie 422: kod, linia treści albo pole komendy, opis.</summary>
public sealed record ApiError(
    string Code,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Line,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Field,
    string Message);

/// <summary>
/// Jedyny kontrakt błędu API: każda odpowiedź spoza 2xx to <c>application/problem+json</c> (RFC 7807) z członem
/// <c>code</c> (stały kod maszynowy); 422 ma dodatkowo <c>errors</c>. Statusy: 400 źle zbudowane żądanie,
/// 401/403 uwierzytelnienie i uprawnienia, 404 nieznany identyfikator, 409 konflikt stanu lub współbieżności,
/// 422 walidacja, 428 brak <c>If-Match</c>.
/// </summary>
public static class ApiProblems
{
    public const string CodeKey = "code";
    public const string ErrorsKey = "errors";

    // Kody nadawane przez sam host (pozostałe pochodzą z modułów).
    public const string BadRequest = "bad_request";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string MethodNotAllowed = "method_not_allowed";
    public const string UnsupportedMediaType = "unsupported_media_type";
    public const string PayloadTooLarge = "payload_too_large";
    public const string InternalError = "internal_error";
    public const string IfMatchRequired = "if_match_required";
    public const string InvalidIfMatch = "invalid_if_match";

    public static IResult Problem(
        int status, string code, string? detail, IEnumerable<ApiError>? errors = null, IReadOnlyDictionary<string, object>? details = null)
    {
        var problem = new ProblemDetails { Status = status, Detail = detail };
        problem.Extensions[CodeKey] = code;
        if (errors is not null)
        {
            problem.Extensions[ErrorsKey] = errors.ToList();
        }

        foreach (var (key, value) in details ?? new Dictionary<string, object>())
        {
            problem.Extensions[key] = value;
        }

        return TypedResults.Problem(problem);
    }

    public static IResult From(Failure failure) => failure.Kind switch
    {
        FailureKind.Validation => Problem(StatusCodes.Status422UnprocessableEntity, failure.Code, failure.Message,
            failure.Errors.Select(e => new ApiError(e.Code, e.Line, e.Field, e.Message))),
        FailureKind.NotFound => Problem(StatusCodes.Status404NotFound, failure.Code, failure.Message),
        // Konflikt może nieść błędy (np. zepsute odwołania przy publikacji) i pola dodatkowe (np. kody blokujące usunięcie).
        FailureKind.Conflict => Problem(StatusCodes.Status409Conflict, failure.Code, failure.Message,
            failure.Errors.Count > 0 ? failure.Errors.Select(e => new ApiError(e.Code, e.Line, e.Field, e.Message)) : null,
            failure.Details),
        FailureKind.Forbidden => Problem(StatusCodes.Status403Forbidden, failure.Code, failure.Message),
        FailureKind.Unauthorized => Problem(StatusCodes.Status401Unauthorized, failure.Code, failure.Message),
        FailureKind.BadRequest => Problem(StatusCodes.Status400BadRequest, failure.Code, failure.Message),
        FailureKind.Unavailable => new RetryAfter(Problem(StatusCodes.Status503ServiceUnavailable, failure.Code, failure.Message)),
        _ => throw new ArgumentOutOfRangeException(nameof(failure), failure.Kind, "Nieznany rodzaj porażki."),
    };

    /// <summary>Wynik przypadku użycia jako odpowiedź HTTP: sukces przez <paramref name="onSuccess"/>, porażka jako problem.</summary>
    public static IResult ToHttp<T>(this Result<T> result, Func<T, IResult> onSuccess)
        => result.TryGetValue(out var value, out var failure) ? onSuccess(value) : From(failure);

    /// <summary>Wynik komendy bez wartości jako odpowiedź HTTP.</summary>
    public static IResult ToHttp(this Result result, Func<IResult> onSuccess)
        => result.TryGetFailure(out var failure) ? From(failure) : onSuccess();

    /// <summary>Domyślny kod problemu dla statusu, gdy odpowiedź nie niesie własnego (np. 401/403 z middleware).</summary>
    public static string DefaultCode(int status) => status switch
    {
        StatusCodes.Status400BadRequest => BadRequest,
        StatusCodes.Status401Unauthorized => Unauthorized,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => NotFound,
        StatusCodes.Status405MethodNotAllowed => MethodNotAllowed,
        StatusCodes.Status413PayloadTooLarge => PayloadTooLarge,
        StatusCodes.Status415UnsupportedMediaType => UnsupportedMediaType,
        StatusCodes.Status422UnprocessableEntity => Failure.ValidationFailedCode,
        StatusCodes.Status428PreconditionRequired => IfMatchRequired,
        >= 500 => InternalError,
        _ => "http_" + status,
    };

    /// <summary>Rejestracja: każdy problem (także z middleware) dostaje <c>code</c>.</summary>
    public static IServiceCollection AddApiProblems(this IServiceCollection services)
        => services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            var status = problem.Status ?? context.HttpContext.Response.StatusCode;
            problem.Extensions.TryAdd(CodeKey, DefaultCode(status));
        });

    /// <summary>Odpowiedź z nagłówkiem <c>Retry-After: 1</c> (503: klient ma ponowić żądanie).</summary>
    private sealed class RetryAfter(IResult inner) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers.RetryAfter = "1";
            return inner.ExecuteAsync(httpContext);
        }
    }
}
