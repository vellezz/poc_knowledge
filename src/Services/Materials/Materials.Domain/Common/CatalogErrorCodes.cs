using Materials.Domain.Codes;

namespace Materials.Domain.Common;

public static class CatalogErrorCodes
{
    public const string InvalidValue = Codes.CodeFormat.InvalidValue;
    public const string Required = "required";
    public const string TooLong = "too_long";
    public const string OutOfRange = "out_of_range";
    public const string InvalidCode = "invalid_code";
    public const string DuplicateValue = "duplicate_value";
    public const string DuplicateLesson = "duplicate_lesson";
    public const string NotAllowed = "not_allowed";
    public const string TooLarge = "too_large";
    public const string VersionNotEditable = "version_not_editable";

    public const string NotTranslation = "not_translation";

    public const string VersionHasTranslation = "version_has_translation";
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

    public const string UnknownContent = "unknown_content";
    public const string UnknownTerm = "unknown_term";
    public const string UnknownSource = "unknown_source";
    public const string UnknownRequiredQuiz = "unknown_required_quiz";
    public const string UnknownExperience = "unknown_experience";
    public const string UnknownTag = "unknown_tag";
    public const string UnknownPerson = "unknown_person";
    public const string UnknownLanguage = "unknown_language";
    public const string UnknownVersion = "unknown_version";
    public const string UnknownCollation = "unknown_collation";
}
