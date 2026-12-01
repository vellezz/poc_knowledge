using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Versions;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Model;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Workflow;

/// <summary>
/// Blokady publikacji wersji materiału, sprawdzane w kolejności: experience, warunek ukończenia, a na końcu ponowne
/// sprawdzenie istnienia wszystkich kodów (słowniki mogły się zmienić od zapisu). Porażka to 409.
/// </summary>
internal static class PublishGuards
{
    /// <param name="version">Wersja ze wszystkimi kolekcjami (bez śledzenia).</param>
    public static async Task<Failure?> CheckAsync(CatalogDbContext db, ContentVersion version, CancellationToken ct)
    {
        if (version.Experiences.Count == 0)
        {
            return Failure.Conflict(CatalogErrors.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");
        }

        if (version.CompletionPercent is null && !version.References.Any(r => r.RequiredForCompletion))
        {
            return Failure.Conflict(CatalogErrors.CompletionConditionRequired,
                "Publikacja wymaga warunku ukończenia: progu przewinięcia albo odwołania wymaganego do ukończenia.");
        }

        var markup = MarkupProcessor.Process(version.BodyMarkdown);
        if (!markup.IsValid)
        {
            return Failure.Conflict(CatalogErrors.InvalidBody, "Treść wersji nie jest poprawna.",
                [.. markup.Errors.Select(e => new ValidationError(e.Code, e.Message, e.Line))]);
        }

        var errors = new List<ValidationError>();
        await new ReferenceChecks(db).CheckAsync(version.Language, StoredCommand(version), markup, VersionData.CopyOf(version), errors, ct);
        return errors.Count == 0
            ? null
            : Failure.Conflict(CatalogErrors.BrokenReference, "Wersja wskazuje kody, które już nie istnieją.", errors);
    }

    /// <summary>Zapisana wersja w kształcie komendy zapisu — wejście dla tych samych sprawdzeń co przy zapisie.</summary>
    private static SaveVersionCommand StoredCommand(ContentVersion v) => new(
        v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand, v.ReviewDueAt, v.IsMajorChange,
        v.CompletionPercent, v.CompletionMinSec, v.MinAppVersion, v.AllowOffline, v.OfflineSizeBytes,
        v.BodyMarkdown,
        [.. v.Experiences.Select(e => e.ExperienceCode)],
        [.. v.Tags.Select(t => t.TagCode)],
        [.. v.People.Select(p => new PersonRef(p.PersonCode, EnumText.ToText(p.Role)))],
        [.. v.Sources.Select(s => new SourceItem(s.Code, s.Text, s.Url, s.Doi))],
        []);
}
