namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

// An event as it arrived: nothing is known to be present yet. ClientEventBatch turns it into a ClientEvent.
public sealed record ClientEventInput(
    Guid? ClientEventId, string? Type, DateTimeOffset? OccurredAt,
    Guid? ContentId, Guid? VersionId, int? ProgressPercent, int? Position, int? TimeSpentSecDelta,
    string? BlockId, string? ItemId, bool? Done, int? Rating,
    Guid? CourseId, Guid? CourseVersionId, Guid? LessonId);
