using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Markup;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>
/// Treść wersji: markdown z dopisanymi id oraz pola wyliczone przez procesor treści (JSON bloków, czysty tekst)
/// i wersje formatu, którym je wyliczono. Powstaje tylko z poprawnego wyniku procesora albo jako kopia zapisanej treści.
/// </summary>
public sealed record Body
{
    private Body(string markdown, string json, string text, int formatVersion, int schemaVersion)
    {
        Markdown = markdown;
        Json = json;
        Text = text;
        FormatVersion = formatVersion;
        SchemaVersion = schemaVersion;
    }

    public string Markdown { get; }

    public string Json { get; }

    public string Text { get; }

    public int FormatVersion { get; }

    public int SchemaVersion { get; }

    /// <param name="markup">Wynik procesora treści; musi być poprawny.</param>
    public static Body From(MarkupResult markup)
    {
        if (!markup.IsValid)
        {
            throw new ArgumentException("Zapisać można tylko poprawną treść.", nameof(markup));
        }

        return new Body(markup.Markdown, markup.BodyJson, markup.BodyText, MarkupProcessor.FormatVersion, MarkupProcessor.SchemaVersion);
    }

    /// <summary>
    /// Kopia zapisanej treści bez ponownego przetwarzania — tylko dla treści, której bieżący procesor już nie przyjmuje
    /// (np. po zmianie formatu).
    /// </summary>
    public Body Copy() => new(Markdown, Json, Text, FormatVersion, SchemaVersion);
}
