namespace Materials.Activity.Domain.ClientEvents;

/// <summary>Stałe kody powodu pominięcia zdarzenia klienta (<c>ignored</c>): bez skutku i bez zapisu.</summary>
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
