using System.Diagnostics;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Model;

namespace Materials.Infrastructure.Markup.Output;

/// <summary>
/// Tekst zastępczy bloku (<c>fallbackText</c>), który starsza aplikacja pokaże zamiast nieznanego bloku.
/// Ta sama logika w odmianie <see cref="ForSearch"/> daje tekst bloku do <c>BodyText</c>: bez adresów
/// i bez tekstu alternatywnego obrazów (do wyszukiwania idą tylko podpisy).
/// </summary>
internal static class FallbackText
{
    private const string Bullet = "• ";
    private const string NestedIndent = "  ";

    public static string Of(Block block) => Render(block, search: false);

    public static string ForSearch(Block block) => Render(block, search: true);

    private static string Render(Block block, bool search) => block switch
    {
        HeadingBlock heading => heading.Text,
        ParagraphBlock paragraph => Text(paragraph.Spans),
        ListBlock list => ListLines(list.Items, list.Ordered, list.Start, search, indent: ""),
        QuoteBlock quote => Lines(Text(quote.Spans), Attribution(quote)),
        ImageBlock image => ImageText(image.Caption, image.Alt, search),
        DividerBlock => "",
        TableBlock table => Lines([table.Header, .. table.Rows], row => string.Join(" | ", row.Select(Text))),
        CalloutBlock callout => Lines(callout.Title, Inner(callout.Blocks, search)),
        StepsBlock steps => Lines(steps.Title, ListLines(steps.Items, ordered: true, steps.Start, search, indent: "")),
        TakeawaysBlock takeaways => Lines(takeaways.Title, ListLines(takeaways.Items, ordered: false, start: null, search, indent: "")),
        ChecklistBlock checklist => Lines(checklist.Title, Lines(checklist.Items, item => Bullet + Text(item.Spans))),
        ExpandableBlock expandable => Lines(expandable.Title, Inner(expandable.Blocks, search)),
        FaqBlock faq => string.Join("\n\n", faq.Items.Select(item => Lines(item.Question, Inner(item.Blocks, search)))),
        GalleryBlock gallery => Lines(gallery.Images, image => ImageText(image.Caption, image.Alt, search)),
        PlayerBlock player => player.Title ?? "",
        StatBlock stat => $"{stat.Value} — {stat.Label}",
        AttachmentBlock attachment => attachment.Label,
        ContentBlock or EmbedBlock => "",
        LinkBlock link => search ? Lines(link.Title, link.Source) : $"{link.Title} ({link.Url})",
        _ => throw new UnreachableException($"Brak tekstu zastępczego dla {block.GetType().Name}."),
    };

    private static string Text(IEnumerable<Span> spans) => string.Concat(spans.Select(span => span.Text));

    private static string? Attribution(QuoteBlock quote)
    {
        string?[] parts = [quote.Author, quote.Source];
        var present = parts.Where(part => !string.IsNullOrWhiteSpace(part)).ToList();
        return present.Count == 0 ? null : "— " + string.Join(", ", present);
    }

    private static string ImageText(string? caption, string alt, bool search) => caption ?? (search ? "" : alt);

    private static string Inner(IEnumerable<Block> blocks, bool search) => Lines(blocks, block => Render(block, search));

    /// <summary>Pozycje w osobnych liniach z „• ” albo numerem (od <paramref name="start"/>); lista zagnieżdżona z wcięciem.</summary>
    private static string ListLines(IReadOnlyList<ListItem> items, bool ordered, int? start, bool search, string indent)
    {
        var lines = new List<string>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            lines.Add(indent + (ordered ? $"{(start ?? 1) + i}. " : Bullet) + Text(item.Spans));
            if (search && item.Image?.Caption is { } caption)
            {
                lines.Add(caption);
            }

            if (item.Items is { Count: > 0 } nested)
            {
                lines.Add(ListLines(nested, item.ItemsOrdered == true, item.ItemsStart, search, indent + NestedIndent));
            }
        }

        return string.Join("\n", lines);
    }

    private static string Lines<T>(IEnumerable<T> items, Func<T, string> text) => Lines(items.Select(text));

    private static string Lines(params IEnumerable<string?> lines) =>
        string.Join("\n", lines.Where(line => !string.IsNullOrWhiteSpace(line)));
}
