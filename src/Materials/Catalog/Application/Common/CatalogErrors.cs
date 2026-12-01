using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Application.Common;

/// <summary>Stałe kody błędów katalogu widoczne w API (pole <c>code</c> problemu i jego <c>errors</c>).</summary>
public static class CatalogErrors
{
    // Walidacja pól komendy (422).
    public const string Required = CatalogErrorCodes.Required;
    public const string TooLong = CatalogErrorCodes.TooLong;
    public const string OutOfRange = CatalogErrorCodes.OutOfRange;
    public const string InvalidValue = CatalogErrorCodes.InvalidValue;
    public const string InvalidCode = "invalid_code";
    public const string DuplicateValue = "duplicate_value";
    public const string NotAllowed = "not_allowed";
    public const string TooLarge = "too_large";

    // Istnienie wskazanych kodów (422).
    public const string UnknownContent = CatalogErrorCodes.UnknownContent;
    public const string UnknownTerm = CatalogErrorCodes.UnknownTerm;
    public const string UnknownSource = "unknown_source";
    public const string UnknownExperience = CatalogErrorCodes.UnknownExperience;
    public const string UnknownTag = CatalogErrorCodes.UnknownTag;
    public const string UnknownPerson = CatalogErrorCodes.UnknownPerson;
    public const string UnknownLanguage = "unknown_language";
    public const string UnknownVersion = "unknown_version";
    public const string UnknownRequiredQuiz = "unknown_required_quiz";
    public const string UnknownCollation = "unknown_collation";
    public const string DuplicateLesson = "duplicate_lesson";

    // Konflikty stanu (409).
    public const string SlugTaken = CatalogErrorCodes.SlugTaken;
    public const string VersionNotEditable = CatalogErrorCodes.VersionNotEditable;
    public const string OpenVersionExists = CatalogErrorCodes.OpenVersionExists;
    public const string ConcurrencyConflict = CatalogErrorCodes.ConcurrencyConflict;
    public const string InUse = CatalogErrorCodes.InUse;
    public const string InvalidTransition = CatalogErrorCodes.InvalidTransition;
    public const string ExperienceRequired = CatalogErrorCodes.ExperienceRequired;
    public const string CompletionConditionRequired = CatalogErrorCodes.CompletionConditionRequired;
    public const string BrokenReference = CatalogErrorCodes.BrokenReference;
    public const string InvalidBody = CatalogErrorCodes.InvalidBody;
    public const string QuizReferenceExists = CatalogErrorCodes.QuizReferenceExists;
    public const string UsedInCourse = CatalogErrorCodes.UsedInCourse;
    public const string LessonsRequired = CatalogErrorCodes.LessonsRequired;
    public const string LessonNotPublished = CatalogErrorCodes.LessonNotPublished;
    public const string OfflineNotAllowed = "offline_not_allowed";

    // Źle zbudowane żądanie (400).
    public const string InvalidCursor = "invalid_cursor";
    public const string InvalidParameter = "invalid_parameter";
    public const string DifferentContent = "different_content";
    public const string InvalidLanguage = "invalid_language";
    public const string InvalidExperience = "invalid_experience";
}
