using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks;

public static class PersistenceConflicts
{
    public const string ConcurrencyConflictCode = "concurrency_conflict";

    public const string RetryLaterCode = "retry_later";

    public static readonly Failure ConcurrencyConflict =
        Failure.Conflict(ConcurrencyConflictCode, "Dane zmienił w międzyczasie ktoś inny. Odśwież je i spróbuj ponownie.");
}
