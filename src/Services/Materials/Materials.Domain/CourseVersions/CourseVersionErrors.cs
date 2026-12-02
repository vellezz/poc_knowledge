using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.CourseVersions;

/// <summary>Porażki wersji kursu (pozostałe operacje obiegu: <see cref="Workflow.EditorialVersionErrors"/>).</summary>
public static class CourseVersionErrors
{
    /// <summary>Zapis wskazuje kody albo lekcje, których nie ma: pozycje listy błędów 422.</summary>
    public static Failure InvalidDraft(IReadOnlyList<ValidationError> unknownCodes) => Failure.Validation(unknownCodes);

    public static readonly Failure ExperienceRequired =
        Failure.Conflict(CatalogErrorCodes.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");

    public static readonly Failure LessonsRequired =
        Failure.Conflict(CatalogErrorCodes.LessonsRequired, "Publikacja wymaga co najmniej jednej lekcji w każdym module.");

    /// <summary>Wersja nie istnieje — także wtedy, gdy jej kurs został usunięty.</summary>
    public static Failure NotFound(Guid versionId) => Failure.NotFound($"Wersja {versionId} nie istnieje.");

    public static Failure OpenVersionExists(LanguageCode language) => Workflow.EditorialVersionErrors.OpenVersionExists("Kurs", language);

    public static Failure LessonsNotPublished(LanguageCode language, IReadOnlyList<Guid> contentIds)
        => Failure.Conflict(CatalogErrorCodes.LessonNotPublished,
            $"Lekcje nie mają opublikowanej wersji w języku '{language}' albo są usunięte.", "contentIds", contentIds.Order().ToList());

    public static Failure UnknownLanguage(string? language)
        => Failure.Validation(ValidationError.ForField("language", "unknown_language", $"Język '{language}' nie istnieje w słowniku."));

    public static Failure UnknownSourceVersion(Guid sourceId)
        => Failure.Validation(ValidationError.ForField("fromVersionId", "unknown_version", $"Wersja {sourceId} nie należy do tego kursu."));
}
