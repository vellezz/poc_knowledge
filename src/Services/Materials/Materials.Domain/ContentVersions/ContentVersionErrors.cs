using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.ContentVersions;

/// <summary>Porażki wersji materiału (pozostałe operacje obiegu: <see cref="Workflow.EditorialVersionErrors"/>).</summary>
public static class ContentVersionErrors
{
    public static readonly Failure ExperienceRequired =
        Failure.Conflict(CatalogErrorCodes.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");

    public static readonly Failure CompletionConditionRequired = Failure.Conflict(CatalogErrorCodes.CompletionConditionRequired,
        "Publikacja wymaga warunku ukończenia: progu przewinięcia albo odwołania wymaganego do ukończenia.");

    /// <summary>Wersja nie istnieje — także wtedy, gdy jej materiał został usunięty.</summary>
    public static Failure NotFound(Guid versionId) => Failure.NotFound($"Wersja {versionId} nie istnieje.");

    public static Failure OpenVersionExists(LanguageCode language) => Workflow.EditorialVersionErrors.OpenVersionExists("Materiał", language);

    /// <summary>Treść szkicu nie przeszła procesora albo wskazuje kody, których nie ma: błędy z liniami i polami.</summary>
    public static Failure InvalidDraft(MarkupResult markup, IReadOnlyList<ValidationError> unknownCodes)
        => Failure.Validation([.. markup.Errors.Select(e => ValidationError.ForLine(e.Line, e.Code, e.Message)), .. unknownCodes]);

    /// <summary>Zapisana treść nie przechodzi bieżącego procesora (np. po zmianie reguł składni).</summary>
    public static Failure InvalidBody(IReadOnlyList<MarkupError> errors)
        => Failure.Conflict(CatalogErrorCodes.InvalidBody, "Treść wersji nie jest poprawna.",
            [.. errors.Select(e => new ValidationError(e.Code, e.Message, e.Line))]);

    public static Failure BrokenReferences(IReadOnlyList<ValidationError> brokenReferences)
        => Failure.Conflict(CatalogErrorCodes.BrokenReference, "Wersja wskazuje kody, które już nie istnieją.", brokenReferences);

    public static Failure UnknownLanguage(string? language)
        => Failure.Validation(ValidationError.ForField("language", "unknown_language", $"Język '{language}' nie istnieje w słowniku."));

    public static Failure UnknownSourceVersion(Guid sourceId)
        => Failure.Validation(ValidationError.ForField("fromVersionId", "unknown_version", $"Wersja {sourceId} nie należy do tego materiału."));
}
