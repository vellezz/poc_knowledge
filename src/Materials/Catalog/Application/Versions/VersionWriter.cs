using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Model;

namespace Materials.Catalog.Application.Versions;

/// <summary>
/// Przenosi dane i przetworzoną treść na encję wersji: pola, treść z polami wyliczonymi, kolekcje podrzędne
/// (zastępowane w całości), spis odwołań i spis mediów (liczone od nowa).
/// </summary>
internal static class VersionWriter
{
    /// <param name="markup">Wynik przetworzenia treści; musi być poprawny.</param>
    public static void Apply(ContentVersion version, VersionData data, MarkupResult markup)
    {
        if (!markup.IsValid)
        {
            throw new ArgumentException("Zapisać można tylko poprawną treść.", nameof(markup));
        }

        ApplyFields(version, data);

        version.BodyMarkdown = markup.Markdown;
        version.BodyJson = markup.BodyJson;
        version.BodyText = markup.BodyText;
        version.BodyFormatVersion = MarkupProcessor.FormatVersion;
        version.BodySchemaVersion = MarkupProcessor.SchemaVersion;

        Replace(version.References, ReferenceListBuilder.Build(markup.References, data.FollowUps, data.RequiredQuizIds));
        Replace(version.Media, markup.MediaCodes
            .Select(code => ExternalId.TryParse(code, out var id) ? id : throw new InvalidOperationException($"Niepoprawny kod medium '{code}' w poprawnej treści."))
            .Distinct()
            .Select(id => new ContentVersionMedia { MediaId = id }));
    }

    /// <summary>
    /// Kopia treści bez ponownego przetwarzania — tylko dla treści zapisanej wcześniej, której bieżący procesor
    /// już nie przyjmuje (np. po zmianie formatu). Spisy przechodzą z wersji źródłowej.
    /// </summary>
    public static void ApplyVerbatim(ContentVersion version, VersionData data, ContentVersion source)
    {
        ApplyFields(version, data);

        version.BodyMarkdown = source.BodyMarkdown;
        version.BodyJson = source.BodyJson;
        version.BodyText = source.BodyText;
        version.BodyFormatVersion = source.BodyFormatVersion;
        version.BodySchemaVersion = source.BodySchemaVersion;

        Replace(version.References, source.References.Select(r => new ContentVersionReference
        {
            Kind = r.Kind, ExternalId = r.ExternalId, Code = r.Code, Placement = r.Placement, Role = r.Role,
            RequiredForCompletion = r.RequiredForCompletion,
        }));
        Replace(version.Media, source.Media.Select(m => new ContentVersionMedia { MediaId = m.MediaId }));
    }

    private static void ApplyFields(ContentVersion version, VersionData data)
    {
        version.Title = data.Title;
        version.Summary = data.Summary;
        version.DurationSec = data.DurationSec;
        version.Level = data.Level;
        version.AgeBand = data.AgeBand;
        version.ReviewDueAt = data.ReviewDueAt;
        version.IsMajorChange = data.IsMajorChange;
        version.CompletionPercent = data.CompletionPercent;
        version.CompletionMinSec = data.CompletionMinSec;
        version.MinAppVersion = data.MinAppVersion;
        version.AllowOffline = data.AllowOffline;
        version.OfflineSizeBytes = data.OfflineSizeBytes;

        Replace(version.Experiences, data.Experiences.Select(code => new ContentVersionExperience { ExperienceCode = code }));
        Replace(version.Tags, data.Tags.Select(code => new ContentVersionTag { TagCode = code }));
        Replace(version.People, data.Persons.Select((p, i) => new ContentVersionPerson { PersonCode = p.Code, Role = p.Role, Order = i }));
        Replace(version.Sources, data.Sources.Select((s, i) => new ContentVersionSource { Code = s.Code, Order = i, Text = s.Text, Url = s.Url, Doi = s.Doi }));
        Replace(version.FollowUps, data.FollowUps.Select((f, i) => new ContentVersionFollowUp
        {
            Order = i, Kind = f.Kind, ExternalId = f.ExternalId, Label = f.Label, Role = f.Role, RequiredForCompletion = f.RequiredForCompletion,
        }));
    }

    /// <summary>Usunięte z kolekcji wiersze EF kasuje jako osierocone (relacja wymagana), nowe wstawia.</summary>
    private static void Replace<T>(List<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        collection.AddRange(items);
    }
}
