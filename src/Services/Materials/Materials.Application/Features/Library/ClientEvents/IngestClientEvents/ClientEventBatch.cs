using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

internal static class ClientEventBatch
{
    public static Result<IReadOnlyList<ClientEvent>> Create(IReadOnlyList<ClientEventInput?>? items)
    {
        if (items is null) return ClientEventBatchErrors.Malformed([ClientEventBatchErrors.Required("events")]);
        if (items.Count > IngestClientEventsCommand.MaxEvents) return ClientEventBatchErrors.TooLarge;

        var events = new List<ClientEvent>(items.Count);
        var errors = new List<ValidationError>();
        for (var index = 0; index < items.Count; index++)
        {
            if (items[index] is { ClientEventId: { } id, Type: { Length: > 0 } type, OccurredAt: { } occurredAt } item && id != Guid.Empty)
            {
                events.Add(new ClientEvent(id, type, occurredAt,
                    item.ContentId, item.VersionId, item.ProgressPercent, item.Position, item.TimeSpentSecDelta,
                    item.BlockId, item.ItemId, item.Done, item.Rating,
                    item.CourseId, item.CourseVersionId, item.LessonId));
                continue;
            }

            errors.AddRange(MissingFields(index, items[index]));
        }

        if (errors.Count > 0) return ClientEventBatchErrors.Malformed(errors);
        return events;
    }

    private static IEnumerable<ValidationError> MissingFields(int index, ClientEventInput? item)
    {
        if (item?.ClientEventId is null || item.ClientEventId == Guid.Empty) yield return ClientEventBatchErrors.Required($"events[{index}].clientEventId");
        if (string.IsNullOrEmpty(item?.Type)) yield return ClientEventBatchErrors.Required($"events[{index}].type");
        if (item?.OccurredAt is null) yield return ClientEventBatchErrors.Required($"events[{index}].occurredAt");
    }
}
