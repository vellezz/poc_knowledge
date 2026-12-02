using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.ClientEvents;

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

    public DateTimeOffset ReceivedAt { get; private set; }

    public static ProcessedClientEvent For(UserId userId, Guid clientEventId, DateTimeOffset receivedAt)
        => new(ProcessedClientEventId.New(), userId, clientEventId, receivedAt);
}
