using Markdig.Parsers;
using Markdig.Syntax;

namespace Materials.Markup.Parsing;

internal sealed class MarkupContainer(BlockParser parser) : ContainerBlock(parser)
{
    public string Name { get; set; } = "";
    public MarkupAttributes Attributes { get; set; } = new();

    /// <summary>Zamknięty linią <c>:::</c>.</summary>
    public bool IsClosed { get; set; }

    /// <summary>Zamknięty w jakikolwiek sposób (także razem z blokiem nadrzędnym albo końcem dokumentu).</summary>
    public bool IsFinished { get; set; }
}
