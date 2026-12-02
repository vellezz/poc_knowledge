using System.Collections.Frozen;

namespace Materials.Infrastructure.Markup.Validation;

internal enum FieldKind
{
    /// <summary>Zwykły tekst, niepusty.</summary>
    Text,

    /// <summary>Własny kod serwisu (np. materiału): wzorzec <see cref="SyntaxValidator.IsCode"/>.</summary>
    Code,

    /// <summary>Identyfikator rzeczy z innego serwisu (plik z rejestru mediów, quiz…): GUID jako base62, <see cref="ExternalId"/>.</summary>
    ExternalId,

    /// <summary>Bezwzględny adres <c>https:</c>.</summary>
    HttpsUrl,

    /// <summary>Jedna z wartości <see cref="FieldSpec.AllowedValues"/>.</summary>
    Choice,
}

/// <summary>Kolumna „Zawartość” tabeli „Bloki specjalne”.</summary>
internal enum BlockContent
{
    /// <summary>Akapity i listy.</summary>
    ParagraphsAndLists,

    /// <summary>Akapit.</summary>
    Paragraphs,

    /// <summary>Lista numerowana; krok może zawierać obraz.</summary>
    OrderedListWithImages,

    /// <summary>Lista punktowana.</summary>
    BulletList,

    /// <summary>Pozycje <c>- [ ] tekst {#id}</c>.</summary>
    ChecklistItems,

    /// <summary>Bloki zwykłego markdownu.</summary>
    PlainMarkdown,

    /// <summary>Pytania jako <c>### Pytanie</c>, pod każdym odpowiedź.</summary>
    FaqQuestions,

    /// <summary>Od <see cref="BlockSpecs.GalleryMinImages"/> do <see cref="BlockSpecs.GalleryMaxImages"/> obrazów.</summary>
    Images,

    /// <summary>Pusta.</summary>
    Empty,
}

internal sealed record FieldSpec(string Name, bool Required, FieldKind Kind, params string[] AllowedValues);

internal sealed record BlockSpec(string Name, BlockContent Content, params FieldSpec[] Fields);

/// <summary>Tabela „Bloki specjalne” ze specyfikacji formatu (docs/spec/materials-domain.md, „Dozwolone elementy składni”).</summary>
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
        new("content", BlockContent.Empty, Required("code", FieldKind.Code)),
        new("link", BlockContent.Empty, Required("url", FieldKind.HttpsUrl), Required("title"), Optional("source")),
        new("embed", BlockContent.Empty, RequiredChoice("kind", "quiz", "exercise", "test", "tool"), Required("code", FieldKind.ExternalId)),
    }.ToFrozenDictionary(spec => spec.Name, StringComparer.Ordinal);
}
