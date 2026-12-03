using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.ContentVersions;

public static class ContentVersionErrors
{
    public static readonly Failure ExperienceRequired =
        Failure.Conflict(CatalogErrorCodes.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");

    public static readonly Failure CompletionConditionRequired = Failure.Conflict(CatalogErrorCodes.CompletionConditionRequired,
        "Publikacja wymaga warunku ukończenia: progu przewinięcia albo odwołania wymaganego do ukończenia.");

    public static Failure NotFound(Guid versionId) => Failure.NotFound($"Wersja {versionId} nie istnieje.");

    public static Failure OpenVersionExists(LanguageCode language) => Workflow.EditorialVersionErrors.OpenVersionExists("Materiał", language);

    public static Failure InvalidDraft(MarkupResult markup, IReadOnlyList<ValidationError> broken)
        => Failure.Validation(
        [
            .. markup.Errors.Select(e => ValidationError.ForLine(e.Line, e.Code, e.Message)),
            .. broken.Where(e => e.Line is not null).OrderBy(e => e.Line),
            .. broken.Where(e => e.Line is null),
        ]);

    public static Failure InvalidBody(IReadOnlyList<MarkupError> errors)
        => Failure.Conflict(CatalogErrorCodes.InvalidBody, "Treść wersji nie jest poprawna.",
            [.. errors.Select(e => new ValidationError(e.Code, e.Message, e.Line))]);

    public static Failure BrokenReferences(IReadOnlyList<ValidationError> brokenReferences)
        => Failure.Conflict(CatalogErrorCodes.BrokenReference, "Wersja wskazuje kody, które już nie istnieją.", brokenReferences);

    public static Failure UnknownLanguage(LanguageCode? language) => Languages.LanguageErrors.Unknown(language);

    public static Failure UnknownSourceVersion(Guid sourceId)
        => Failure.Validation(ValidationError.ForField("fromVersionId", "unknown_version", $"Wersja {sourceId} nie należy do tego materiału."));
}
