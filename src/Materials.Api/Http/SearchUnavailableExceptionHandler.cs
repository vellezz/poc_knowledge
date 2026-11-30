using Materials.Search;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

/// <summary>
/// Niedostępny silnik wyszukiwania (odmowa połączenia, limit czasu, 5xx) z dowolnego endpointu: 503
/// <c>search_unavailable</c> z <c>Retry-After: 5</c> — nigdy 500 ani pusty wynik udający brak trafień.
/// </summary>
internal sealed class SearchUnavailableExceptionHandler(IProblemDetailsService problems, ILogger<SearchUnavailableExceptionHandler> logger)
    : IExceptionHandler
{
    public const string SearchUnavailable = "search_unavailable";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not SearchUnavailableException unavailable)
        {
            return false;
        }

        logger.LogWarning("Silnik wyszukiwania niedostępny: {Reason}", unavailable.Message);
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = "5";
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Service Unavailable",
            Detail = "Wyszukiwanie jest chwilowo niedostępne. Ponów żądanie.",
        };
        problem.Extensions[ApiProblems.CodeKey] = SearchUnavailable;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });
    }
}
