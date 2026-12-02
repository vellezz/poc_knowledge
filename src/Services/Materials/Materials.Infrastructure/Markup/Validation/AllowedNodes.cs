using System.Collections.Frozen;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Parsing;
using static Materials.Infrastructure.Markup.MarkupErrorCodes;

namespace Materials.Infrastructure.Markup.Validation;

/// <summary>
/// Biała lista typów węzłów drzewa Markdig (tabele „Formatowanie w tekście” i „Bloki w zwykłym markdownie”
/// oraz bloki specjalne). Węzeł spoza listy jest błędem; <see cref="Reject"/> dobiera mu kod.
/// To, czy dozwolony węzeł stoi w dozwolonym miejscu, sprawdza <see cref="SyntaxValidator"/>.
/// </summary>
internal static class AllowedNodes
{
    public static FrozenSet<Type> Blocks { get; } = new[]
    {
        typeof(HeadingBlock),
        typeof(ParagraphBlock),
        typeof(ListBlock),
        typeof(ListItemBlock),
        typeof(QuoteBlock),
        typeof(ThematicBreakBlock),
        typeof(Table),
        typeof(TableRow),
        typeof(TableCell),
        typeof(MarkupContainer),
    }.ToFrozenSet();

    public static FrozenSet<Type> Inlines { get; } = new[]
    {
        typeof(LiteralInline),
        typeof(LineBreakInline),
        typeof(EmphasisInline), // tylko '*' i '**'; '~~' odrzuca walidator
        typeof(LinkInline), // link i obraz
        typeof(LinkDelimiterInline), // niesparowany „[” (np. „[0, 1)”): zwykły tekst „[”, dzieci to dalszy tekst
        typeof(MalformedLinkInline), // nieudany link: walidator zgłasza błąd celu
        typeof(TaskList), // tylko w :::checklist
    }.ToFrozenSet();

    public static (string Code, string Message) Reject(MarkdownObject node) => node switch
    {
        CodeBlock => (CodeNotAllowed, "Bloki kodu (``` oraz tekst wcięty o 4 spacje) są niedozwolone."),
        CodeInline => (CodeNotAllowed, "Kod w tekście (`…`) jest niedozwolony."),
        HtmlBlock or HtmlInline => (HtmlNotAllowed, "HTML jest niedozwolony."),
        HtmlEntityInline => (HtmlNotAllowed, "Encje HTML (&…;) są niedozwolone; wpisz znak bezpośrednio."),
        StrayClosingFence => (UnknownBlock, "Zamknięcie „:::” bez otwartego bloku specjalnego."),
        LinkReferenceDefinitionGroup or LinkReferenceDefinition =>
            (UnknownBlock, "Definicje odnośników („[x]: adres”) są niedozwolone; link zapisuje się jako [tekst](cel)."),
        AutolinkInline => (InlineNotAllowed, "Link zapisuje się jako [tekst](https://adres)."),
        StrayIdGroupInline => (InvalidId, "Identyfikator {#id} zapisuje się raz, na końcu ostatniej linii pozycji lub nagłówka."),
        Block => (UnknownBlock, "Niedozwolony element składni."),
        _ => (InlineNotAllowed, "Niedozwolony element w tekście; dozwolone są **pogrubienie**, *kursywa* i [link](cel)."),
    };
}
