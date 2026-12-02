using Bff.Experience.Shared.Http;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Awaria wywołania serwisu jako problem BFF-a: przekroczony czas (limit próby albo całości w potoku odporności,
/// <see cref="TimeoutRejectedException"/>) → 504 <c>downstream.timeout</c>; brak połączenia albo otwarty wyłącznik
/// (<see cref="HttpRequestException"/>, <see cref="BrokenCircuitException"/>) albo zerwane ciało odpowiedzi
/// (<see cref="IOException"/>) → 503 <c>downstream.unavailable</c>. Nieczytelne żądanie klienta
/// (<see cref="BadHttpRequestException"/>, np. ciało ponad limit) → jego status (413 <c>payload_too_large</c>).
/// Odpowiedź serwisu ponad limit buforowania (<see cref="DownstreamResponseTooLargeException"/>) → 502
/// <c>downstream.response_too_large</c>. Awarie serwisu są logowane.
/// Żądanie przerwane przez klienta i inne wyjątki zostają dla domyślnej obsługi (500 <c>internal_error</c>).
/// </summary>
public sealed partial class DownstreamExceptionHandler(IProblemDetailsService problems, ILogger<DownstreamExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            return false;
        }

        int status;
        string code;
        string detail;
        if (ClientRequestFailure(exception) is { } badRequest)
        {
            // Żądanie klienta, którego nie da się odczytać (np. ciało ponad limit → 413) — błąd klienta, nie serwisu.
            status = badRequest.StatusCode;
            httpContext.Response.StatusCode = status;
            var clientProblem = new ProblemDetails { Status = status, Detail = badRequest.Message };
            clientProblem.Extensions[BffProblems.CodeKey] = BffProblems.DefaultCode(status);
            return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = clientProblem, Exception = exception });
        }

        switch (Classify(exception))
        {
            case DownstreamFailure.Timeout:
                (status, code, detail) = (StatusCodes.Status504GatewayTimeout, BffProblems.DownstreamTimeout, "Serwis materiałów nie odpowiedział w czasie.");
                break;
            case DownstreamFailure.Unavailable:
                (status, code, detail) = (StatusCodes.Status503ServiceUnavailable, BffProblems.DownstreamUnavailable, "Serwis materiałów jest niedostępny.");
                break;
            case DownstreamFailure.ResponseTooLarge:
                (status, code, detail) = (StatusCodes.Status502BadGateway, BffProblems.DownstreamResponseTooLarge, "Odpowiedź serwisu materiałów jest za duża.");
                break;
            default:
                return false;
        }

        LogDownstreamFailure(logger, status, exception);
        httpContext.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Detail = detail };
        problem.Extensions[BffProblems.CodeKey] = code;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem, Exception = exception });
    }

    /// <summary>Błąd odczytu żądania klienta (Kestrel albo limit ciała BFF-a) gdziekolwiek w łańcuchu wyjątków.</summary>
    public static BadHttpRequestException? ClientRequestFailure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is BadHttpRequestException bad)
            {
                return bad;
            }
        }

        return null;
    }

    /// <summary>Rodzaj awarii z łańcucha wyjątków (klient Refit i potok odporności mogą je opakowywać).</summary>
    public static DownstreamFailure Classify(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case DownstreamResponseTooLargeException:
                    return DownstreamFailure.ResponseTooLarge;
                case TimeoutRejectedException:
                    return DownstreamFailure.Timeout;
                // IOException: m.in. HttpIOException przy zerwanym ciele odpowiedzi serwisu (ResponseBufferingHandler).
                case BrokenCircuitException or HttpRequestException or IOException:
                    return DownstreamFailure.Unavailable;
            }
        }

        return DownstreamFailure.None;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wywołanie serwisu materiałów nie powiodło się ({Status}).")]
    private static partial void LogDownstreamFailure(ILogger logger, int status, Exception exception);
}
