namespace Materials.Activity.Domain.ClientEvents;

/// <summary>
/// Zdarzenie klienta w postaci przyjętej z partii, przed sprawdzeniem: pola poza trzema pierwszymi zależą od typu
/// i mogą być nieobecne albo spoza zakresu.
/// </summary>
public sealed record ClientEventInput(
    Guid ClientEventId, string Type, DateTimeOffset OccurredAt,
    Guid? ContentId, Guid? VersionId, int? ProgressPercent, int? Position, int? TimeSpentSecDelta,
    string? BlockId, string? ItemId, bool? Done, int? Rating,
    Guid? CourseId, Guid? CourseVersionId, Guid? LessonId);
