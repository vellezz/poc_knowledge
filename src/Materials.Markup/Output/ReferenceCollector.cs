using Materials.Markup.Model;

namespace Materials.Markup.Output;

internal sealed record CollectedReferences(
    IReadOnlyList<MarkupReference> References,
    IReadOnlyList<string> MediaCodes,
    IReadOnlyList<ChecklistItemRef> ChecklistItems);

/// <summary>
/// Spis odwołań (linki <c>content:</c>/<c>cite:</c>/<c>term:</c>, bloki <c>:::content</c> i <c>:::embed</c>)
/// w kolejności pierwszego wystąpienia, spis kodów mediów (posortowany) i pozycji list do odhaczania.
/// Powtórzenia kodów są porównywane bez rozróżniania wielkości liter, jak w bazie (kolacje CI).
/// </summary>
internal sealed class ReferenceCollector
{
    private const string ContentKind = "content";

    private readonly List<MarkupReference> _references = [];
    private readonly HashSet<(string Kind, string Code)> _seenReferences = new(new ReferenceKeyComparer());
    private readonly List<string> _media = [];
    private readonly List<ChecklistItemRef> _checklistItems = [];

    public static CollectedReferences Collect(IEnumerable<Block> blocks)
    {
        var collector = new ReferenceCollector();
        collector.Visit(blocks);
        var media = collector._media.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToList();
        return new CollectedReferences(collector._references, media, collector._checklistItems);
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
                AddReference(ContentKind, content.Code);
                break;
            case EmbedBlock embed:
                AddReference(embed.Kind, embed.Code);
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
            if (link is not null && link.Kind != SpanLink.Url)
            {
                AddReference(link.Kind, link.Target);
            }
        }
    }

    private void AddReference(string kind, string code)
    {
        if (_seenReferences.Add((kind, code)))
        {
            _references.Add(new MarkupReference(kind, code));
        }
    }

    private sealed class ReferenceKeyComparer : IEqualityComparer<(string Kind, string Code)>
    {
        public bool Equals((string Kind, string Code) x, (string Kind, string Code) y) =>
            StringComparer.Ordinal.Equals(x.Kind, y.Kind) && StringComparer.OrdinalIgnoreCase.Equals(x.Code, y.Code);

        public int GetHashCode((string Kind, string Code) key) =>
            HashCode.Combine(StringComparer.Ordinal.GetHashCode(key.Kind), StringComparer.OrdinalIgnoreCase.GetHashCode(key.Code));
    }
}
