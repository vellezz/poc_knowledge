using Materials.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

/// <summary>
/// Centralna obsługa ofiary zakleszczenia SQL Servera (błąd 1205), także opakowanej przez EF (np. w
/// <c>DbUpdateException</c>): dowolny endpoint odpowiada 503 <c>retry_later</c> z <c>Retry-After: 1</c> zamiast 500.
/// Inne wyjątki przechodzą dalej do domyślnej obsługi (500 <c>internal_error</c> bez szczegółów).
/// </summary>
internal sealed class DatabaseBusyExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public const string RetryLater = "retry_later";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (!SqlErrors.IsDeadlockVictim(exception))
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = "1";
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Service Unavailable",
            Detail = "Baza danych przerwała operację z powodu konfliktu z innym żądaniem. Ponów żądanie.",
        };
        problem.Extensions[ApiProblems.CodeKey] = RetryLater;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });
    }
}
