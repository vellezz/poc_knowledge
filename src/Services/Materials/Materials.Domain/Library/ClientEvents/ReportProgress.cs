using Materials.Domain.Library.Progress;

namespace Materials.Domain.Library.ClientEvents;

/// <summary><c>progress</c>: procent, pozycja czytania w języku wersji i przyrost czasu — każde opcjonalne.</summary>
public sealed record ReportProgress(
    Guid ClientEventId, DateTimeOffset OccurredAt, Guid ContentId, Guid VersionId,
    ProgressPercent? Percent, Position? Position, TimeSpentDelta? TimeSpent)
    : ContentVersionEvent(ClientEventId, OccurredAt, ContentId, VersionId)
{
    public override string Type => ClientEventTypes.Progress;
}
