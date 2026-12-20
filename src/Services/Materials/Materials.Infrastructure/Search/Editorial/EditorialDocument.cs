using System.Text.Json.Serialization;

namespace Materials.Infrastructure.Search.Editorial;

// One document per version, drafts included; the panel finds a material by any of its versions.
internal sealed class EditorialDocument
{
    [JsonPropertyName("id")] public required string Id { get; init; }

    [JsonPropertyName("kind")] public required string Kind { get; init; }

    [JsonPropertyName("language")] public required string Language { get; init; }

    [JsonPropertyName("title")] public required string Title { get; init; }

    [JsonPropertyName("summary"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Summary { get; init; }

    [JsonPropertyName("tagNames")] public required IReadOnlyList<string> TagNames { get; init; }

    [JsonPropertyName("body")] public required string Body { get; init; }
}
