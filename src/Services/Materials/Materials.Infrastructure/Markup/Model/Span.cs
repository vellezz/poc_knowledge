using System.Text.Json.Serialization;

namespace Materials.Infrastructure.Markup.Model;

internal sealed record Span(string Text)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Bold { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Italic { get; init; }

    public SpanLink? Link { get; init; }

    public bool HasSameFormatting(Span other) => Bold == other.Bold && Italic == other.Italic && Link == other.Link;
}

internal sealed record SpanLink(string Kind, string Target)
{
    [JsonIgnore]
    public int Line { get; init; }

    public const string Url = "url";
    public const string Place = "place";
}
