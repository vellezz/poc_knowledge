using System.Text.Json.Serialization;

namespace Materials.Infrastructure.Markup.Model;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HeadingBlock), "heading")]
[JsonDerivedType(typeof(ParagraphBlock), "paragraph")]
[JsonDerivedType(typeof(ListBlock), "list")]
[JsonDerivedType(typeof(QuoteBlock), "quote")]
[JsonDerivedType(typeof(ImageBlock), "image")]
[JsonDerivedType(typeof(DividerBlock), "divider")]
[JsonDerivedType(typeof(TableBlock), "table")]
[JsonDerivedType(typeof(CalloutBlock), "callout")]
[JsonDerivedType(typeof(StepsBlock), "steps")]
[JsonDerivedType(typeof(TakeawaysBlock), "takeaways")]
[JsonDerivedType(typeof(ChecklistBlock), "checklist")]
[JsonDerivedType(typeof(ExpandableBlock), "expandable")]
[JsonDerivedType(typeof(FaqBlock), "faq")]
[JsonDerivedType(typeof(GalleryBlock), "gallery")]
[JsonDerivedType(typeof(VideoBlock), "video")]
[JsonDerivedType(typeof(AudioBlock), "audio")]
[JsonDerivedType(typeof(StatBlock), "stat")]
[JsonDerivedType(typeof(AttachmentBlock), "attachment")]
[JsonDerivedType(typeof(ContentBlock), "content")]
[JsonDerivedType(typeof(LinkBlock), "link")]
[JsonDerivedType(typeof(EmbedBlock), "embed")]
internal abstract record Block
{
    [JsonPropertyOrder(-1)]
    public string? Id { get; init; }
}

internal sealed record HeadingBlock(int Level, string Text) : Block;

internal sealed record ParagraphBlock(IReadOnlyList<Span> Spans) : Block;

internal sealed record ListBlock(bool Ordered, int? Start, IReadOnlyList<ListItem> Items) : Block;

internal sealed record QuoteBlock(IReadOnlyList<Span> Spans, string? Author = null, string? Source = null, string? Variant = null) : Block;

internal sealed record ImageBlock(string Media, string Alt, string? Caption) : Block;

internal sealed record DividerBlock : Block;

internal sealed record TableBlock(IReadOnlyList<IReadOnlyList<Span>> Header, IReadOnlyList<IReadOnlyList<IReadOnlyList<Span>>> Rows) : Block;

internal sealed record CalloutBlock(string Variant, string? Title, IReadOnlyList<Block> Blocks) : Block;

internal sealed record StepsBlock(string? Title, int? Start, IReadOnlyList<ListItem> Items) : Block;

internal sealed record TakeawaysBlock(string? Title, IReadOnlyList<ListItem> Items) : Block;

internal sealed record ChecklistBlock(string? Title, IReadOnlyList<ChecklistItem> Items) : Block;

internal sealed record ExpandableBlock(string Title, IReadOnlyList<Block> Blocks) : Block;

internal sealed record FaqBlock(IReadOnlyList<FaqItem> Items) : Block;

internal sealed record GalleryBlock(IReadOnlyList<Image> Images) : Block;

internal abstract record PlayerBlock(string Media, string? Title) : Block;

internal sealed record VideoBlock(string Media, string? Title) : PlayerBlock(Media, Title);

internal sealed record AudioBlock(string Media, string? Title) : PlayerBlock(Media, Title);

internal sealed record StatBlock(string Value, string Label) : Block;

internal sealed record AttachmentBlock(string Media, string Label) : Block;

internal sealed record ContentBlock(string Code) : Block
{
    [JsonIgnore]
    public int Line { get; init; }
}

internal sealed record LinkBlock(string Url, string Title, string? Source) : Block;

internal sealed record EmbedBlock(string Kind, string Code) : Block
{
    [JsonIgnore]
    public int Line { get; init; }
}

internal sealed record ListItem(
    IReadOnlyList<Span> Spans,
    IReadOnlyList<ListItem>? Items = null,
    bool? ItemsOrdered = null,
    int? ItemsStart = null,
    Image? Image = null);

internal sealed record ChecklistItem(string Id, IReadOnlyList<Span> Spans);

internal sealed record FaqItem(string Id, string Question, IReadOnlyList<Block> Blocks);

internal sealed record Image(string Media, string Alt, string? Caption);
