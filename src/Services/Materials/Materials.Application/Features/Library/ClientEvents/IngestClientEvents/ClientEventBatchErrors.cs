using Materials.Application.BuildingBlocks;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

public static class ClientEventBatchErrors
{
    public const string InvalidBatchCode = "invalid_batch";

    public static readonly Failure Malformed = Failure.BadRequest(InvalidBatchCode,
        "Partia musi mieć listę events, a każde zdarzenie: clientEventId, type i occurredAt.");

    public static readonly Failure TooLarge = Failure.BadRequest(InvalidBatchCode,
        $"Partia może zawierać najwyżej {IngestClientEventsCommand.MaxEvents} zdarzeń.");

    public static readonly Failure RetryLater = Failure.Unavailable(PersistenceConflicts.RetryLaterCode, "Zapis koliduje z równoległym żądaniem. Ponów partię.");
}
