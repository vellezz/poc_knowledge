using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Materials.Shared.Http;

/// <summary>
/// Centralna obsługa ofiary zakleszczenia SQL Servera (błąd 1205), także opakowanej przez EF (np. w
/// <c>DbUpdateException</c>): dowolny endpoint odpowiada 503 <c>retry_later</c> z <c>Retry-After: 1</c> zamiast 500.
/// Inne wyjątki przechodzą dalej do domyślnej obsługi (500 <c>internal_error</c> bez szczegółów).
/// </summary>
internal sealed class DatabaseBusyExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public const string RetryLater = "retry_later";
    private const int DeadlockVictim = 1205;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (!IsDeadlockVictim(exception))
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

    /// <summary>Szuka <see cref="SqlException"/> z błędem 1205 w łańcuchu wyjątków (także w <see cref="AggregateException"/>).</summary>
    internal static bool IsDeadlockVictim(Exception? exception)
    {
        for (var depth = 0; exception is not null && depth < 16; depth++)
        {
            switch (exception)
            {
                case SqlException sql when sql.Number == DeadlockVictim || sql.Errors.Cast<SqlError>().Any(e => e.Number == DeadlockVictim):
                    return true;
                case AggregateException aggregate:
                    return aggregate.InnerExceptions.Any(IsDeadlockVictim);
            }

            exception = exception.InnerException;
        }

        return false;
    }
}
