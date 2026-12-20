using Materials.Domain.Common;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Model;

namespace Materials.Infrastructure.Markup.Output;

internal sealed record CollectedReferences(
    IReadOnlyList<MarkupReference> References,
    IReadOnlyList<MarkupCitation> Citations,
    IReadOnlyList<Guid> MediaIds,
    IReadOnlyList<ChecklistItemRef> ChecklistItems);

internal sealed class ReferenceCollector
{
    private const string CiteKind = "cite";
    private const string ContentKind = "content";

    private readonly List<MarkupReference> _references = [];
    private readonly List<MarkupCitation> _citations = [];
    private readonly List<string> _media = [];
    private readonly List<ChecklistItemRef> _checklistItems = [];

    public static CollectedReferences Collect(IEnumerable<Block> blocks)
    {
        var collector = new ReferenceCollector();
        collector.Visit(blocks);
        var media = collector._media.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(ExternalIdOf).ToList();
        return new CollectedReferences(collector._references, collector._citations, media, collector._checklistItems);
    }

    private void Visit(IEnumerable<Block> blocks)
    {
        foreach (var block in blocks)
        {
            Visit(block);
        }
    }

    private void Visit(Block block)
    {
        switch (block)
        {
            case ParagraphBlock paragraph:
                Visit(paragraph.Spans);
                break;
            case QuoteBlock quote:
                Visit(quote.Spans);
                break;
            case ListBlock list:
                Visit(list.Items);
                break;
            case StepsBlock steps:
                Visit(steps.Items);
                break;
            case TakeawaysBlock takeaways:
                Visit(takeaways.Items);
                break;
            case TableBlock table:
                foreach (var cell in table.Rows.Prepend(table.Header).SelectMany(row => row))
                {
                    Visit(cell);
                }

                break;
            case CalloutBlock callout:
                Visit(callout.Blocks);
                break;
            case ExpandableBlock expandable:
                Visit(expandable.Blocks);
                break;
            case FaqBlock faq:
                Visit(faq.Items.SelectMany(item => item.Blocks));
                break;
            case ChecklistBlock checklist:
                foreach (var item in checklist.Items)
                {
                    _checklistItems.Add(new ChecklistItemRef(checklist.Id!, item.Id));
                    Visit(item.Spans);
                }

                break;
            case ImageBlock image:
                _media.Add(image.Media);
                break;
            case GalleryBlock gallery:
                _media.AddRange(gallery.Images.Select(image => image.Media));
                break;
            case PlayerBlock player:
                _media.Add(player.Media);
                break;
            case AttachmentBlock attachment:
                _media.Add(attachment.Media);
                break;
            case ContentBlock content:
                AddExternalReference(ReferenceKind.Content, Guid.ParseExact(content.Code, "D"), content.Line);
                break;
            case EmbedBlock embed:
                AddExternalReference(EnumText.Parse<ReferenceKind>(embed.Kind), ExternalIdOf(embed.Code), embed.Line);
                break;
        }
    }

    private void Visit(IReadOnlyList<ListItem> items)
    {
        foreach (var item in items)
        {
            Visit(item.Spans);
            if (item.Image is { } image)
            {
                _media.Add(image.Media);
            }

            if (item.Items is { } nested)
            {
                Visit(nested);
            }
        }
    }

    private void Visit(IEnumerable<Span> spans)
    {
        foreach (var link in spans.Select(span => span.Link))
        {
            if (link is null || link.Kind is SpanLink.Url or SpanLink.Place)
            {
                continue;
            }

            if (link.Kind == CiteKind)
            {
                AddCitation(link.Target, link.Line);
            }
            else if (link.Kind == ContentKind)
            {
                AddExternalReference(ReferenceKind.Content, Guid.ParseExact(link.Target, "D"), link.Line);
            }
            else
            {
                AddCodeReference(EnumText.Parse<ReferenceKind>(link.Kind), link.Target, link.Line);
            }
        }
    }

    private void AddCodeReference(ReferenceKind kind, string code, int line)
    {
        if (!_references.Any(r => r.Kind == kind && string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase)))
        {
            _references.Add(MarkupReference.ToCode(kind, code, line));
        }
    }

    private void AddExternalReference(ReferenceKind kind, Guid externalId, int line)
    {
        if (!_references.Any(r => r.Kind == kind && r.ExternalId == externalId))
        {
            _references.Add(MarkupReference.ToExternal(kind, externalId, line));
        }
    }

    private void AddCitation(string code, int line)
    {
        if (!_citations.Any(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)))
        {
            _citations.Add(new MarkupCitation(code, line));
        }
    }

    // The validator has already accepted the document, so a code that does not decode is a parser defect and must not be stored as an empty id.
    private static Guid ExternalIdOf(string code)
        => ExternalId.TryParse(code, out var id) ? id : throw new InvalidOperationException($"Kod '{code}' w poprawnej treści nie jest identyfikatorem base62.");
}
