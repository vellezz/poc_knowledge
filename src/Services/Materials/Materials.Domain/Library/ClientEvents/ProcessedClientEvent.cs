using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.ClientEvents;

/// <summary>
/// Znacznik zastosowanego zdarzenia klienta. Zdarzenie jest stosowane najwyżej raz na użytkownika i <c>clientEventId</c>:
/// znacznik zapisuje się w tej samej transakcji co skutek zdarzenia, a indeks unikalny przegrywa równoległą powtórkę, która
/// po ponowieniu widzi znacznik (<see cref="ProcessedClientEventErrors.AlreadyApplied"/>). Pominięte zdarzenia (<c>ignored</c>)
/// nie mają znacznika — poprawione można wysłać ponownie.
/// </summary>
public sealed class ProcessedClientEvent : AggregateRoot<ProcessedClientEventId>
{
    private ProcessedClientEvent()
    {
    }

    private ProcessedClientEvent(ProcessedClientEventId id, UserId userId, Guid clientEventId, DateTimeOffset receivedAt)
        : base(id)
    {
        UserId = userId;
        ClientEventId = clientEventId;
        ReceivedAt = receivedAt;
    }

    public UserId UserId { get; private set; }

    public Guid ClientEventId { get; private set; }

    /// <summary>Czas serwera przyjęcia partii.</summary>
    public DateTimeOffset ReceivedAt { get; private set; }

    public static ProcessedClientEvent For(UserId userId, Guid clientEventId, DateTimeOffset receivedAt)
        => new(ProcessedClientEventId.New(), userId, clientEventId, receivedAt);
}
