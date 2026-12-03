using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.CourseVersions;

public static class CourseVersionErrors
{
    public static Failure InvalidDraft(IReadOnlyList<ValidationError> unknownCodes) => Failure.Validation(unknownCodes);

    public static readonly Failure ExperienceRequired =
        Failure.Conflict(CatalogErrorCodes.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");

    public static readonly Failure LessonsRequired =
        Failure.Conflict(CatalogErrorCodes.LessonsRequired, "Publikacja wymaga co najmniej jednej lekcji w każdym module.");

    public static Failure NotFound(Guid versionId) => Failure.NotFound($"Wersja {versionId} nie istnieje.");

    public static Failure OpenVersionExists(LanguageCode language) => Workflow.EditorialVersionErrors.OpenVersionExists("Kurs", language);

    public static Failure LessonsNotPublished(LanguageCode language, IReadOnlyList<ContentId> contentIds)
        => Failure.Conflict(CatalogErrorCodes.LessonNotPublished,
            $"Lekcje nie mają opublikowanej wersji w języku '{language}' albo są usunięte.", "contentIds", contentIds.Select(id => id.Value).Order().ToList());

    public static readonly Failure UnknownTargetState = Failure.Validation(
        ValidationError.ForField("to", CatalogErrorCodes.InvalidValue, "Stan docelowy to draft, in_review, approved, published albo withdrawn."));

    public static Failure UnknownSourceVersion(Guid sourceId)
        => Failure.Validation(ValidationError.ForField("fromVersionId", CatalogErrorCodes.UnknownVersion, $"Wersja {sourceId} nie należy do tego kursu."));
}
