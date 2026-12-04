using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Parsing;
using static Materials.Infrastructure.Markup.MarkupErrorCodes;

namespace Materials.Infrastructure.Markup.Validation;

internal sealed class SyntaxErrors
{
    private readonly List<MarkupError> _errors = [];

    public IReadOnlyList<MarkupError> InDocumentOrder() => [.. _errors.Distinct().OrderBy(e => e.Line)];

    public void Report(string code, MarkdownObject node, string message) => _errors.Add(new(code, node.Line + 1, message));

    public void ReportMisplaced(Block block, string rule)
    {
        if (block is MarkupContainer container)
        {
            Report(NestedBlock, container, $"Bloku :::{container.Name} nie można umieścić w innym bloku ani liście.");
        }
        else
        {
            Report(InvalidBlockContent, block, rule);
        }
    }

    public IEnumerable<Block> Allowed(ContainerBlock parent)
    {
        foreach (var block in parent)
        {
            if (AllowedNodes.Blocks.Contains(block.GetType()))
            {
                yield return block;
            }
            else
            {
                var (code, message) = AllowedNodes.Reject(block);
                Report(code, block, message);
            }
        }
    }

    public IEnumerable<Inline> Allowed(ContainerInline parent)
    {
        foreach (var inline in parent)
        {
            if (AllowedNodes.Inlines.Contains(inline.GetType()))
            {
                yield return inline;
            }
            else
            {
                var (code, message) = AllowedNodes.Reject(inline);
                Report(code, inline, message);
            }
        }
    }
}
