namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

/// <summary>
/// Zdarzenie zapisane przez aplikację (także offline) i wysłane w partii. <see cref="OccurredAt"/> to czas klienta:
/// niezaufany, przycinany do czasu serwera, bez dolnej granicy. Pola poza trzema pierwszymi zależą od typu.
/// </summary>
public sealed record ClientEvent(
    Guid ClientEventId, string Type, DateTimeOffset OccurredAt,
    Guid? ContentId, Guid? VersionId, int? ProgressPercent, int? Position, int? TimeSpentSecDelta,
    string? BlockId, string? ItemId, bool? Done, int? Rating,
    Guid? CourseId, Guid? CourseVersionId, Guid? LessonId);
