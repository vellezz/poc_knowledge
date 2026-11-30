using Materials.Shared.Results;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Common;

/// <summary>
/// Rozpoznawanie błędów SQL Servera, które są oczekiwanym skutkiem współbieżności (naruszenie indeksu unikalnego,
/// ofiara zakleszczenia). Każdy inny <see cref="DbUpdateException"/> ma polecieć dalej jako błąd serwisu.
/// </summary>
internal static class SqlErrors
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;
    private const int DeadlockVictim = 1205;

    /// <param name="indexName">Gdy podany: tylko naruszenie tego indeksu (nazwa jest w komunikacie SQL Servera).</param>
    public static bool IsUniqueViolation(DbUpdateException exception, string? indexName = null)
        => exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
           && (indexName is null || sql.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase));

    public static bool IsDeadlock(DbUpdateException exception)
        => exception.InnerException is SqlException { Number: DeadlockVictim };

    /// <summary>
    /// Przegrana współbieżności w dowolnym poleceniu: naruszenie indeksu unikalnego albo ofiara zakleszczenia.
    /// <c>ExecuteUpdate</c> zgłasza <see cref="SqlException"/> wprost, <c>SaveChanges</c> opakowuje ją w <see cref="DbUpdateException"/>.
    /// </summary>
    public static bool IsConcurrencyLoss(Exception exception)
        => (exception as SqlException ?? exception.InnerException as SqlException) is
            { Number: UniqueIndexViolation or UniqueConstraintViolation or DeadlockVictim };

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
