using System.Text.Json.Serialization;
using Materials.Domain.Common;
using Materials.Infrastructure.Search;
using Materials.Infrastructure.Search.Lemmas;
using Materials.Infrastructure.Search.Text;

namespace Materials.Infrastructure.Search.Engine;

internal sealed class IndexedDocument
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("kind")] public required string Kind { get; init; }
    [JsonPropertyName("language")] public required string Language { get; init; }
    [JsonPropertyName("slug")] public required string Slug { get; init; }

    [JsonPropertyName("type"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Type { get; init; }

    [JsonPropertyName("title")] public required string Title { get; init; }

    [JsonPropertyName("summary"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Summary { get; init; }

    [JsonPropertyName("tagNames")] public required IReadOnlyList<string> TagNames { get; init; }

    [JsonPropertyName("moduleTitles"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? ModuleTitles { get; init; }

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

    [JsonPropertyName("titleFolded")] public required string TitleFolded { get; init; }

    [JsonPropertyName("bodyFolded")] public required string BodyFolded { get; init; }

    public static IndexedDocument From(SearchDocument document, ILemmatizer? lemmatizer)
    {
        var title = Highlight.Strip(document.Title);
        var body = Highlight.Strip(document.BodyText);
        return new IndexedDocument
        {
            Id = document.Id.ToString(),
            Kind = EnumText.ToText(document.Kind),
            Language = document.Language.Value,
            Slug = document.Slug,
            Type = document.Type,
            Title = title,
            Summary = document.Summary,
            TagNames = document.TagNames,
            ModuleTitles = document.ModuleTitles,
            TagCodes = document.TagCodes,
            BodyText = body,
            Experiences = [.. document.Experiences.Select(e => e.Value)],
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

internal sealed class IndexedHit
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("kind")] public string? Kind { get; set; }
    [JsonPropertyName("slug")] public string? Slug { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("bodyText")] public string? BodyText { get; set; }
    [JsonPropertyName("_formatted")] public FormattedHit? Formatted { get; set; }
}

internal sealed class FormattedHit
{
    [JsonPropertyName("bodyText")] public string? BodyText { get; set; }
}
