using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;
using SharedSqlErrors = Materials.Shared.Persistence.SqlErrors;

namespace Materials.Catalog.Application.Common;

/// <summary>
/// Błędy SQL Servera w katalogu: rozpoznawanie przegranej współbieżności pochodzi z
/// <see cref="SharedSqlErrors"/>, tu zostaje polityka ponawiania „utwórz albo nadpisz” z kodem błędu katalogu.
/// </summary>
internal static class SqlErrors
{
    /// <inheritdoc cref="SharedSqlErrors.IsUniqueViolation"/>
    public static bool IsUniqueViolation(DbUpdateException exception, string? indexName = null)
        => SharedSqlErrors.IsUniqueViolation(exception, indexName);

    /// <inheritdoc cref="SharedSqlErrors.IsDeadlock"/>
    public static bool IsDeadlock(DbUpdateException exception) => SharedSqlErrors.IsDeadlock(exception);

    /// <inheritdoc cref="SharedSqlErrors.IsConcurrencyLoss"/>
    public static bool IsConcurrencyLoss(Exception exception) => SharedSqlErrors.IsConcurrencyLoss(exception);

    /// <summary>
    /// „Utwórz albo nadpisz” odporne na wyścig: gdy równoległe żądanie wstawiło ten sam klucz między odczytem
    /// a zapisem, próba jest powtarzana raz (rekord już istnieje, więc staje się aktualizacją). Druga porażka to 409.
    /// </summary>
    public static async Task<Result<T>> UpsertWithRetryAsync<T>(CatalogDbContext db, Func<Task<T>> attempt)
    {
        for (var retry = 0; ; retry++)
        {
            try
            {
                return await attempt();
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception) || IsDeadlock(exception))
            {
                db.ChangeTracker.Clear();
                if (retry >= 1)
                {
                    return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Ten sam wpis zmienia równolegle ktoś inny. Spróbuj ponownie.");
                }
            }
        }
    }
}
