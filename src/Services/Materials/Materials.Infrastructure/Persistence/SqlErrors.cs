using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence;

/// <summary>
/// Rozpoznawanie błędów SQL Servera, które są oczekiwanym skutkiem współbieżności (naruszenie indeksu unikalnego,
/// ofiara zakleszczenia). Każdy inny <see cref="DbUpdateException"/> ma polecieć dalej jako błąd serwisu.
/// </summary>
public static class SqlErrors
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

    /// <summary>Szuka <see cref="SqlException"/> z błędem 1205 w łańcuchu wyjątków (także w <see cref="AggregateException"/>).</summary>
    public static bool IsDeadlockVictim(Exception? exception)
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
