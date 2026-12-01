using System.Text.Json.Serialization;

namespace Materials.Catalog.Domain.Markup.Model;

/// <summary>Fragment tekstu o jednym formatowaniu. Twarde łamanie linii to znak <c>\n</c> w <see cref="Text"/>.</summary>
internal sealed record Span(string Text)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Bold { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Italic { get; init; }

    public SpanLink? Link { get; init; }

    public bool HasSameFormatting(Span other) => Bold == other.Bold && Italic == other.Italic && Link == other.Link;
}

/// <param name="Kind"><c>url|content|cite|term</c>.</param>
/// <param name="Target">Pełny adres dla <c>url</c>, sam kod (bez schematu) dla pozostałych.</param>
internal sealed record SpanLink(string Kind, string Target)
{
    public const string Url = "url";
}
