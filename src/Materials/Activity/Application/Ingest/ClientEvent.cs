namespace Materials.Activity.Application.Ingest;

/// <summary>
/// Zdarzenie zapisane przez aplikację (także offline) i wysłane w partii. <see cref="OccurredAt"/> to czas klienta:
/// niezaufany, przycinany do czasu serwera, bez dolnej granicy. Pola poza trzema pierwszymi zależą od typu.
/// </summary>
public sealed record ClientEvent(
    Guid ClientEventId, string Type, DateTimeOffset OccurredAt,
    Guid? ContentId, Guid? VersionId, int? ProgressPercent, int? Position, int? TimeSpentSecDelta,
    string? BlockId, string? ItemId, bool? Done, int? Rating,
    Guid? CourseId, Guid? CourseVersionId, Guid? LessonId);

/// <summary>Wynik jednego zdarzenia partii: <see cref="Status"/> z <see cref="ClientEventStatus"/>, <see cref="Reason"/> tylko dla <c>ignored</c>.</summary>
public sealed record ClientEventResult(Guid ClientEventId, string Status, string? Reason = null)
{
    public static ClientEventResult Applied(Guid id) => new(id, ClientEventStatus.Applied);

    public static ClientEventResult Duplicate(Guid id) => new(id, ClientEventStatus.Duplicate);

    public static ClientEventResult Ignored(Guid id, string reason) => new(id, ClientEventStatus.Ignored, reason);
}

public static class ClientEventStatus
{
    /// <summary>Zastosowane i zapisane w <c>ProcessedClientEvent</c>.</summary>
    public const string Applied = "applied";

    /// <summary>To zdarzenie (ten sam użytkownik i <c>clientEventId</c>) zostało już zastosowane; nic się nie zmieniło.</summary>
    public const string Duplicate = "duplicate";

    /// <summary>Bez skutku i bez zapisu (można je wysłać ponownie, np. poprawione); powód w <c>reason</c>.</summary>
    public const string Ignored = "ignored";
}

/// <summary>Stałe kody powodu dla <see cref="ClientEventStatus.Ignored"/>.</summary>
public static class IgnoreReason
{
    public const string UnknownContent = "unknown_content";
    public const string NotInExperience = "not_in_experience";
    public const string InvalidValue = "invalid_value";
    public const string UnknownChecklistItem = "unknown_checklist_item";

    /// <summary>Wersja kursu nieznana, nigdy nieopublikowana, z usuniętego kursu albo innego kursu niż <c>courseId</c>.</summary>
    public const string UnknownCourse = "unknown_course";

    /// <summary><c>lesson_opened</c> dla kursu, na który użytkownik nie jest zapisany.</summary>
    public const string NotEnrolled = "not_enrolled";

    /// <summary>Lekcja nie należy do wersji kursu, na którą użytkownik jest zapisany.</summary>
    public const string UnknownLesson = "unknown_lesson";

    public const string UnknownType = "unknown_type";
}

public static class ClientEventTypes
{
    public const string ContentOpened = "content_opened";
    public const string Progress = "progress";
    public const string ChecklistItem = "checklist_item";
    public const string Rating = "rating";
    public const string FavoriteAdded = "favorite_added";
    public const string FavoriteRemoved = "favorite_removed";
    public const string CourseEnrolled = "course_enrolled";
    public const string LessonOpened = "lesson_opened";
}
