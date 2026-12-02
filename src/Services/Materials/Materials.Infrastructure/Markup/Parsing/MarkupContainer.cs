using Markdig.Parsers;
using Markdig.Syntax;

namespace Materials.Infrastructure.Markup.Parsing;

internal sealed class MarkupContainer(BlockParser parser) : ContainerBlock(parser)
{
    public string Name { get; set; } = "";
    public MarkupAttributes Attributes { get; set; } = new();

    /// <summary>Pozycja w tekście źródłowym tuż za nazwą bloku (tu wstawia się <c>{#id}</c>, gdy nie ma nawiasu).</summary>
    public int NameEnd { get; set; }

    /// <summary>Pozycja <c>{</c> nawiasu z polami w tekście źródłowym; -1, gdy blok nie ma nawiasu.</summary>
    public int AttributesStart { get; set; } = -1;

    /// <summary>Zamknięty linią <c>:::</c>.</summary>
    public bool IsClosed { get; set; }

    /// <summary>Zamknięty w jakikolwiek sposób (także razem z blokiem nadrzędnym albo końcem dokumentu).</summary>
    public bool IsFinished { get; set; }
}
