using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence;

public static class SqlErrors
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;
    private const int DeadlockVictim = 1205;

    public static bool IsUniqueViolation(DbUpdateException exception)
        => exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation };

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
