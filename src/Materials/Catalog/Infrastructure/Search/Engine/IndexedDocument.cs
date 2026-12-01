using System.Text.Json.Serialization;
using Materials.Catalog.Application.Search;
using Materials.Catalog.Infrastructure.Search.Lemmas;
using Materials.Catalog.Infrastructure.Search.Text;

namespace Materials.Catalog.Infrastructure.Search.Engine;

/// <summary>
/// Dokument w indeksie Meilisearch (klucz główny <c>contentId</c>). Pola lematów są tylko dla języka z lematyzatorem;
/// pola puste nie są zapisywane. Pola <c>*Folded</c> to tekst bez znaków diakrytycznych. Znaki zarezerwowane na
/// znaczniki podświetlenia są usuwane z tekstu.
/// </summary>
internal sealed class IndexedDocument
{
    [JsonPropertyName("contentId")] public required string ContentId { get; init; }
    [JsonPropertyName("language")] public required string Language { get; init; }
    [JsonPropertyName("slug")] public required string Slug { get; init; }
    [JsonPropertyName("type")] public required string Type { get; init; }
    [JsonPropertyName("title")] public required string Title { get; init; }

    [JsonPropertyName("summary"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Summary { get; init; }

    [JsonPropertyName("tagNames")] public required IReadOnlyList<string> TagNames { get; init; }
    [JsonPropertyName("tagCodes")] public required IReadOnlyList<string> TagCodes { get; init; }
    [JsonPropertyName("bodyText")] public required string BodyText { get; init; }
    [JsonPropertyName("experiences")] public required IReadOnlyList<string> Experiences { get; init; }

    [JsonPropertyName("level"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Level { get; init; }

    [JsonPropertyName("ageBand"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AgeBand { get; init; }

    [JsonPropertyName("publishedAt")] public required long PublishedAt { get; init; }

    [JsonPropertyName("titleLemmas"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TitleLemmas { get; init; }

    [JsonPropertyName("bodyLemmas"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BodyLemmas { get; init; }

    /// <summary>Tytuł bez znaków diakrytycznych (<see cref="TextFolding"/>): silnik nie sprowadza „ł” do „l”.</summary>
    [JsonPropertyName("titleFolded")] public required string TitleFolded { get; init; }

    [JsonPropertyName("bodyFolded")] public required string BodyFolded { get; init; }

    public static IndexedDocument From(SearchDocument document, ILemmatizer? lemmatizer)
    {
        var title = Highlight.Strip(document.Title);
        var body = Highlight.Strip(document.BodyText);
        return new IndexedDocument
        {
            ContentId = document.ContentId.ToString(),
            Language = document.Language,
            Slug = document.Slug,
            Type = document.Type,
            Title = title,
            Summary = document.Summary,
            TagNames = document.TagNames,
            TagCodes = document.TagCodes,
            BodyText = body,
            Experiences = document.Experiences,
            Level = document.Level,
            AgeBand = document.AgeBand,
            PublishedAt = document.PublishedAtUnix,
            TitleLemmas = lemmatizer is null ? null : LemmaText.Of(title, lemmatizer),
            BodyLemmas = lemmatizer is null ? null : LemmaText.Of(body, lemmatizer),
            TitleFolded = TextFolding.Fold(title),
            BodyFolded = TextFolding.Fold(body),
        };
    }
}

/// <summary>Trafienie z silnika: pola potrzebne do wyniku i fragmentu oraz sformatowana (przycięta, podświetlona) treść.</summary>
internal sealed class IndexedHit
{
    [JsonPropertyName("contentId")] public string? ContentId { get; set; }
    [JsonPropertyName("slug")] public string? Slug { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("bodyText")] public string? BodyText { get; set; }
    [JsonPropertyName("_formatted")] public FormattedHit? Formatted { get; set; }
}

internal sealed class FormattedHit
{
    [JsonPropertyName("bodyText")] public string? BodyText { get; set; }
}
