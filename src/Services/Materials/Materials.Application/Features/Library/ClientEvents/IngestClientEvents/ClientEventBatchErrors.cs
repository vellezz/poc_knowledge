using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

/// <summary>Porażki całej partii zdarzeń klienta.</summary>
public static class ClientEventBatchErrors
{
    public const string InvalidBatchCode = "invalid_batch";

    /// <summary>Brak listy zdarzeń albo zdarzenie bez <c>clientEventId</c>, <c>type</c> lub <c>occurredAt</c> (400).</summary>
    public static readonly Failure Malformed = Failure.BadRequest(InvalidBatchCode,
        "Partia musi mieć listę events, a każde zdarzenie: clientEventId, type i occurredAt.");

    /// <summary>Więcej niż <see cref="IngestClientEvents.MaxEvents"/> zdarzeń (400).</summary>
    public static readonly Failure TooLarge = Failure.BadRequest(InvalidBatchCode,
        $"Partia może zawierać najwyżej {IngestClientEvents.MaxEvents} zdarzeń.");

    /// <summary>
    /// Zdarzenie przegrało współbieżność przy każdej próbie: partia jest przerywana (503 z <c>Retry-After</c>). Zdarzenia
    /// zatwierdzone wcześniej zostają; ponowiona partia dostanie dla nich <c>duplicate</c>.
    /// </summary>
    public static readonly Failure RetryLater = Failure.Unavailable("retry_later", "Zapis koliduje z równoległym żądaniem. Ponów partię.");
}
