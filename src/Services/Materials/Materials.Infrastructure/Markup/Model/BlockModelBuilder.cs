using Markdig.Extensions.Tables;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Ids;
using Materials.Infrastructure.Markup.Parsing;
using Materials.Infrastructure.Markup.Validation;
using Md = Markdig.Syntax;
using MdInlines = Markdig.Syntax.Inlines;

namespace Materials.Infrastructure.Markup.Model;

/// <summary>
/// Jedyne miejsce, które czyta drzewo Markdig na potrzeby wyjścia: zamienia poprawny dokument na listę
/// <see cref="Block"/>. Zapis JSON, tekst zastępczy, tekst do wyszukiwania i spis odwołań czytają już tylko model.
/// Zakłada drzewo po walidacji (wymagane pola są, typy węzłów są z białej listy).
/// </summary>
internal sealed class BlockModelBuilder(IdAssignment ids)
{
    private const string MediaPrefix = "media:";

    public static IReadOnlyList<Block> Build(Md.MarkdownDocument document, IdAssignment ids) =>
        new BlockModelBuilder(ids).Flow(document);

    private List<Block> Flow(Md.ContainerBlock parent) => [.. parent.Select(Convert)];

    private Block Convert(Md.Block block) => block switch
    {
        MarkupContainer container => Special(container),
        Md.HeadingBlock heading => new HeadingBlock(heading.Level, SpanBuilder.PlainText(heading.Inline)) { Id = ids.IdOf(heading) },
        Md.ParagraphBlock paragraph when SyntaxValidator.IsSingleImage(paragraph, out var image) => ImageBlockOf(image),
        Md.ParagraphBlock paragraph => new ParagraphBlock(SpanBuilder.Build(paragraph.Inline)),
        Md.ListBlock list => new ListBlock(list.IsOrdered, StartOf(list), Items(list)),
        Md.QuoteBlock quote => new QuoteBlock(Paragraphs(quote)),
        Md.ThematicBreakBlock => new DividerBlock(),
        Table table => TableOf(table),
        _ => throw Unexpected(block),
    };

    private Block Special(MarkupContainer container)
    {
        var fields = container.Attributes.Fields;
        string? Field(string name) => fields.FirstOrDefault(f => f.Key == name).Value;
        string Required(string name) => Field(name) ?? throw Unexpected(container);

        Block block = container.Name switch
        {
            "callout" => new CalloutBlock(Required("variant"), Field("title"), Flow(container)),
            "quote" => new QuoteBlock(Paragraphs(container), Field("author"), Field("source"), Field("variant")),
            "steps" => new StepsBlock(Field("title"), StartOf(SingleList(container)), Items(SingleList(container))),
            "takeaways" => new TakeawaysBlock(Field("title"), Items(SingleList(container))),
            "checklist" => new ChecklistBlock(Field("title"), ChecklistItems(SingleList(container))),
            "expandable" => new ExpandableBlock(Required("title"), Flow(container)),
            "faq" => new FaqBlock(FaqItems(container)),
            "gallery" => new GalleryBlock(GalleryImages(container)),
            "video" => new VideoBlock(Required("media"), Field("title")),
            "audio" => new AudioBlock(Required("media"), Field("title")),
            "stat" => new StatBlock(Required("value"), Required("label")),
            "attachment" => new AttachmentBlock(Required("media"), Required("label")),
            "content" => new ContentBlock(Required("code")),
            "link" => new LinkBlock(Required("url"), Required("title"), Field("source")),
            "embed" => new EmbedBlock(Required("kind"), Required("code")),
            _ => throw Unexpected(container),
        };
        return block with { Id = ids.IdOf(container) };
    }

    private static Md.ListBlock SingleList(MarkupContainer container) =>
        container.Count == 1 && container[0] is Md.ListBlock list ? list : throw Unexpected(container);

    /// <summary>Pozycje listy; w <c>:::steps</c> obraz pozycji (walidator dopuszcza jeden) trafia do <see cref="ListItem.Image"/>.</summary>
    private static List<ListItem> Items(Md.ListBlock list) =>
    [
        .. list.OfType<Md.ListItemBlock>().Select(item =>
        {
            var paragraphs = item.OfType<Md.ParagraphBlock>().ToList();
            var nested = item.OfType<Md.ListBlock>().FirstOrDefault();
            var image = paragraphs
                .SelectMany(p => p.Inline is null ? [] : Md.MarkdownObjectExtensions.Descendants<MdInlines.LinkInline>(p.Inline))
                .FirstOrDefault(link => link.IsImage);
            return new ListItem(
                JoinParagraphs(paragraphs),
                nested is null ? null : Items(nested),
                nested is { IsOrdered: true } ? true : null,
                nested is null ? null : StartOf(nested),
                image is null ? null : ImageOf(image));
        }),
    ];

    /// <summary>Numer pierwszej pozycji listy numerowanej; <c>null</c> dla 1 i dla listy punktowanej.</summary>
    private static int? StartOf(Md.ListBlock list) =>
        list.IsOrdered && int.TryParse(list.OrderedStart, out var start) && start != 1 ? start : null;

    private List<ChecklistItem> ChecklistItems(Md.ListBlock list) =>
    [
        .. list.OfType<Md.ListItemBlock>()
            .Select(item => (Md.ParagraphBlock)item[0])
            .Select(paragraph => new ChecklistItem(ids.IdOf(paragraph), SpanBuilder.Build(paragraph.Inline))),
    ];

    private List<FaqItem> FaqItems(MarkupContainer container)
    {
        var items = new List<FaqItem>();
        Md.HeadingBlock? question = null;
        var answer = new List<Block>();
        foreach (var child in container)
        {
            if (child is Md.HeadingBlock heading)
            {
                AddItem();
                question = heading;
                answer = [];
            }
            else
            {
                answer.Add(Convert(child));
            }
        }

        AddItem();
        return items;

        void AddItem()
        {
            if (question is not null)
            {
                items.Add(new FaqItem(ids.IdOf(question), SpanBuilder.PlainText(question.Inline), answer));
            }
        }
    }

    private static List<Image> GalleryImages(MarkupContainer container) =>
    [
        .. container.OfType<Md.ParagraphBlock>()
            .SelectMany(paragraph => paragraph.Inline?.OfType<MdInlines.LinkInline>() ?? [])
            .Where(link => link.IsImage)
            .Select(ImageOf),
    ];

    private static TableBlock TableOf(Table table)
    {
        var rows = table.OfType<TableRow>().Select(row => (row.IsHeader, Cells: Cells(row))).ToList();
        var header = rows.FirstOrDefault(row => row.IsHeader).Cells ?? [];
        return new TableBlock(header, [.. rows.Where(row => !row.IsHeader).Select(row => row.Cells)]);

        static IReadOnlyList<IReadOnlyList<Span>> Cells(TableRow row) =>
            [.. row.OfType<TableCell>().Select(cell => JoinParagraphs(cell.OfType<Md.ParagraphBlock>()))];
    }

    /// <summary>Akapity cytatu jako jeden tekst; kolejne akapity oddziela pusta linia.</summary>
    private static IReadOnlyList<Span> Paragraphs(Md.ContainerBlock container) => JoinParagraphs(container.OfType<Md.ParagraphBlock>());

    private static IReadOnlyList<Span> JoinParagraphs(IEnumerable<Md.ParagraphBlock> paragraphs)
    {
        var spans = new List<Span>();
        foreach (var paragraph in paragraphs)
        {
            var next = SpanBuilder.Build(paragraph.Inline);
            if (next.Count == 0)
            {
                continue;
            }

            if (spans.Count > 0)
            {
                spans.Add(new Span("\n\n"));
            }

            spans.AddRange(next);
        }

        return spans.Count == 0 ? [] : MergeAdjacent(spans);
    }

    private static List<Span> MergeAdjacent(List<Span> spans)
    {
        var merged = new List<Span>(spans.Count);
        foreach (var span in spans)
        {
            if (merged.Count > 0 && merged[^1].HasSameFormatting(span))
            {
                merged[^1] = merged[^1] with { Text = merged[^1].Text + span.Text };
            }
            else
            {
                merged.Add(span);
            }
        }

        return merged;
    }

    private static ImageBlock ImageBlockOf(MdInlines.LinkInline inline)
    {
        var image = ImageOf(inline);
        return new ImageBlock(image.Media, image.Alt, image.Caption);
    }

    private static Image ImageOf(MdInlines.LinkInline image)
    {
        var url = image.Url ?? "";
        var media = url.StartsWith(MediaPrefix, StringComparison.Ordinal) ? url[MediaPrefix.Length..] : url;
        return new Image(media, SpanBuilder.PlainText(image), string.IsNullOrWhiteSpace(image.Title) ? null : image.Title);
    }

    private static InvalidOperationException Unexpected(Md.MarkdownObject node) =>
        new($"Węzeł {node.GetType().Name} w linii {node.Line + 1} nie przeszedł walidacji; model buduje się tylko z poprawnego dokumentu.");
}
