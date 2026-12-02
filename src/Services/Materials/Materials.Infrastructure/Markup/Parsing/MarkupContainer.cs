using Markdig.Parsers;
using Markdig.Syntax;

namespace Materials.Infrastructure.Markup.Parsing;

internal sealed class MarkupContainer(BlockParser parser) : ContainerBlock(parser)
{
    public string Name { get; set; } = "";
    public MarkupAttributes Attributes { get; set; } = new();

    public int NameEnd { get; set; }

    public int AttributesStart { get; set; } = -1;

    public bool IsClosed { get; set; }

    public bool IsFinished { get; set; }
}
