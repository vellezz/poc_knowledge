using System.Collections.Frozen;

namespace Materials.Infrastructure.Markup.Validation;

internal enum FieldKind
{
    Text,

    Code,

    ExternalId,

    ContentId,

    HttpsUrl,

    Choice,
}

internal enum BlockContent
{
    ParagraphsAndLists,

    Paragraphs,

    OrderedListWithImages,

    BulletList,

    ChecklistItems,

    PlainMarkdown,

    FaqQuestions,

    Images,

    Empty,
}

internal sealed record FieldSpec(string Name, bool Required, FieldKind Kind, params string[] AllowedValues);

internal sealed record BlockSpec(string Name, BlockContent Content, params FieldSpec[] Fields);

internal static class BlockSpecs
{
    public const int GalleryMinImages = 2;
    public const int GalleryMaxImages = 10;

    private static FieldSpec Required(string name, FieldKind kind = FieldKind.Text) => new(name, true, kind);
    private static FieldSpec Optional(string name) => new(name, false, FieldKind.Text);
    private static FieldSpec RequiredChoice(string name, params string[] values) => new(name, true, FieldKind.Choice, values);
    private static FieldSpec OptionalChoice(string name, params string[] values) => new(name, false, FieldKind.Choice, values);

    public static FrozenDictionary<string, BlockSpec> All { get; } = new BlockSpec[]
    {
        new("callout", BlockContent.ParagraphsAndLists, RequiredChoice("variant", "info", "tip", "warning", "doctor"), Optional("title")),
        new("quote", BlockContent.Paragraphs, Optional("author"), Optional("source"), OptionalChoice("variant", "pull")),
        new("steps", BlockContent.OrderedListWithImages, Optional("title")),
        new("takeaways", BlockContent.BulletList, Optional("title")),
        new("checklist", BlockContent.ChecklistItems, Optional("title")),
        new("expandable", BlockContent.PlainMarkdown, Required("title")),
        new("faq", BlockContent.FaqQuestions),
        new("gallery", BlockContent.Images),
        new("video", BlockContent.Empty, Required("media", FieldKind.ExternalId), Optional("title")),
        new("audio", BlockContent.Empty, Required("media", FieldKind.ExternalId), Optional("title")),
        new("stat", BlockContent.Empty, Required("value"), Required("label")),
        new("attachment", BlockContent.Empty, Required("media", FieldKind.ExternalId), Required("label")),
        new("content", BlockContent.Empty, Required("code", FieldKind.ContentId)),
        new("link", BlockContent.Empty, Required("url", FieldKind.HttpsUrl), Required("title"), Optional("source")),
        new("embed", BlockContent.Empty, RequiredChoice("kind", "quiz", "exercise", "test", "tool"), Required("code", FieldKind.ExternalId)),
    }.ToFrozenDictionary(spec => spec.Name, StringComparer.Ordinal);
}
