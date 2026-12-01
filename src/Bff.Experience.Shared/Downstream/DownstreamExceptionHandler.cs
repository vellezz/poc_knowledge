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
/// (<see cref="HttpRequestException"/>, <see cref="BrokenCircuitException"/>) → 503 <c>downstream.unavailable</c>.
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
        switch (Classify(exception))
        {
            case DownstreamFailure.Timeout:
                (status, code, detail) = (StatusCodes.Status504GatewayTimeout, BffProblems.DownstreamTimeout, "Serwis materiałów nie odpowiedział w czasie.");
                break;
            case DownstreamFailure.Unavailable:
                (status, code, detail) = (StatusCodes.Status503ServiceUnavailable, BffProblems.DownstreamUnavailable, "Serwis materiałów jest niedostępny.");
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

    /// <summary>Rodzaj awarii z łańcucha wyjątków (klient Refit i potok odporności mogą je opakowywać).</summary>
    public static DownstreamFailure Classify(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case TimeoutRejectedException:
                    return DownstreamFailure.Timeout;
                case BrokenCircuitException or HttpRequestException:
                    return DownstreamFailure.Unavailable;
            }
        }

        return DownstreamFailure.None;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wywołanie serwisu materiałów nie powiodło się ({Status}).")]
    private static partial void LogDownstreamFailure(ILogger logger, int status, Exception exception);
}
