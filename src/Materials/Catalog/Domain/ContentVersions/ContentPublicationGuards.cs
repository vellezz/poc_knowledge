using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Markup;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>
/// Blokady publikacji wersji materiału, sprawdzane w kolejności: experience, warunek ukończenia, poprawność treści,
/// a na końcu istnienie wszystkich wskazanych kodów (słowniki mogły się zmienić od zapisu). Porażka to 409.
/// </summary>
public static class ContentPublicationGuards
{
    /// <summary>Blokady wynikające z samej wersji; sukces niesie przetworzoną treść do sprawdzenia kodów.</summary>
    public static Result<MarkupResult> CheckVersion(ContentVersion version)
    {
        if (version.Experiences.Count == 0)
        {
            return Failure.Conflict(CatalogErrorCodes.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");
        }

        if (!version.HasCompletionCondition)
        {
            return Failure.Conflict(CatalogErrorCodes.CompletionConditionRequired,
                "Publikacja wymaga warunku ukończenia: progu przewinięcia albo odwołania wymaganego do ukończenia.");
        }

        var markup = MarkupProcessor.Process(version.Body.Markdown);
        if (!markup.IsValid)
        {
            return Failure.Conflict(CatalogErrorCodes.InvalidBody, "Treść wersji nie jest poprawna.",
                [.. markup.Errors.Select(e => new ValidationError(e.Code, e.Message, e.Line))]);
        }

        return markup;
    }

    /// <param name="brokenReferences">Kody wskazane przez wersję, których już nie ma (sprawdzenie jak przy zapisie).</param>
    public static Result<Done> CheckReferences(IReadOnlyList<ValidationError> brokenReferences)
        => brokenReferences.Count == 0
            ? Done.Value
            : Failure.Conflict(CatalogErrorCodes.BrokenReference, "Wersja wskazuje kody, które już nie istnieją.", brokenReferences);
}
