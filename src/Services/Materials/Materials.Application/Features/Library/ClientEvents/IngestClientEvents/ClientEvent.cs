namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

public sealed record ClientEvent(
    Guid ClientEventId, string Type, DateTimeOffset OccurredAt,
    Guid? ContentId, Guid? VersionId, int? ProgressPercent, int? Position, int? TimeSpentSecDelta,
    string? BlockId, string? ItemId, bool? Done, int? Rating,
    Guid? CourseId, Guid? CourseVersionId, Guid? LessonId);
