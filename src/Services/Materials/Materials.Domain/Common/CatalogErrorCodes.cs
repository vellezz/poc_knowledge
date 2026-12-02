using Materials.Domain.Codes;

namespace Materials.Domain.Common;

/// <summary>Kody błędów reguł domenowych katalogu (pole <c>code</c> problemu); te same wartości zna API.</summary>
public static class CatalogErrorCodes
{
    public const string InvalidValue = Codes.CodeFormat.InvalidValue;
    public const string Required = "required";
    public const string TooLong = "too_long";
    public const string OutOfRange = "out_of_range";
    public const string SlugTaken = "slug_taken";
    public const string VersionNotEditable = "version_not_editable";
    public const string OpenVersionExists = "open_version_exists";
    public const string ConcurrencyConflict = "concurrency_conflict";
    public const string InvalidTransition = "invalid_transition";
    public const string ExperienceRequired = "experience_required";
    public const string CompletionConditionRequired = "completion_condition_required";
    public const string BrokenReference = "broken_reference";
    public const string InvalidBody = "invalid_body";
    public const string QuizReferenceExists = "quiz_reference_exists";
    public const string UsedInCourse = "used_in_course";
    public const string LessonsRequired = "lessons_required";
    public const string LessonNotPublished = "lesson_not_published";
    public const string InUse = "in_use";

    // Kody wskazane przez wersję, które nie istnieją (pozycje listy błędów zapisu albo blokady publikacji).
    public const string UnknownContent = "unknown_content";
    public const string UnknownTerm = "unknown_term";
    public const string UnknownExperience = "unknown_experience";
    public const string UnknownTag = "unknown_tag";
    public const string UnknownPerson = "unknown_person";
}
