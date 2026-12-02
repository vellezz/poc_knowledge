using System.Text.RegularExpressions;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Parsing;
using static Materials.Infrastructure.Markup.MarkupErrorCodes;

namespace Materials.Infrastructure.Markup.Validation;

/// <summary>
/// Przejście po drzewie Markdig. Każdy węzeł przechodzi najpierw przez białą listę <see cref="AllowedNodes"/>,
/// potem przez reguły miejsca (co może stać w liście, cytacie, bloku specjalnym — wg <see cref="BlockSpecs"/>).
/// Id są sprawdzane tylko wtedy, gdy są zapisane; brakujące nadaje kolejny krok zapisu.
/// </summary>
internal sealed partial class SyntaxValidator
{
    private const int MaxListDepth = 2;
    private const int MaxTableColumns = 3;
    private const int FirstHeadingLevel = 2;
    private const int LastHeadingLevel = 5;
    private const string MediaPrefix = "media:";
    private static readonly string[] LinkCodePrefixes = ["content:", "cite:", "term:"];

    private const string CodeRule = "dozwolone są litery łacińskie bez znaków diakrytycznych, cyfry i myślnik";
    private const string ExternalIdRule = "identyfikator to GUID zapisany jako 22 znaki base62 (0-9, A-Z, a-z)";

    private readonly List<MarkupError> _errors = [];
    private readonly HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);
    private int _previousHeadingLevel;

    [GeneratedRegex("^[A-Za-z0-9-]+$")]
    private static partial Regex CodePattern();

    /// <summary>Wzorzec id i kodów: <c>^[A-Za-z0-9-]+$</c>.</summary>
    public static bool IsCode(string value) => CodePattern().IsMatch(value);

    public static IReadOnlyList<MarkupError> Validate(MarkdownDocument document)
    {
        var validator = new SyntaxValidator();
        validator.ValidateFlow(document, insideSpecial: false);
        return [.. validator._errors.Distinct().OrderBy(e => e.Line)];
    }

    // ---- Bloki ----

    private void ValidateFlow(ContainerBlock parent, bool insideSpecial)
    {
        foreach (var block in Allowed(parent))
        {
            switch (block)
            {
                case MarkupContainer container when insideSpecial:
                    Report(NestedBlock, container, $"Bloku :::{container.Name} nie można umieścić w innym bloku specjalnym.");
                    break;
                case MarkupContainer container:
                    ValidateSpecial(container);
                    break;
                case HeadingBlock heading:
                    ValidateHeading(heading);
                    break;
                case ParagraphBlock paragraph when IsSingleImage(paragraph, out var image):
                    ValidateImage(image);
                    break;
                case ParagraphBlock paragraph:
                    ValidateInlines(paragraph.Inline, InlineRules.Text);
                    break;
                case ListBlock list:
                    ValidateList(list, depth: 1, ListKind.Plain);
                    break;
                case QuoteBlock quote:
                    ValidateQuote(quote);
                    break;
                case ThematicBreakBlock:
                    break;
                case Table table:
                    ValidateTable(table);
                    break;
                default:
                    ReportMisplaced(block, "Ten element nie może stać w tym miejscu.");
                    break;
            }
        }
    }

    private void ValidateHeading(HeadingBlock heading, bool isFaqQuestion = false)
    {
        ValidateIdOnly(heading.GetMarkupAttributes(), heading, "Nagłówek");
        ValidateInlines(heading.Inline, InlineRules.Plain("Nagłówek to zwykły tekst — bez formatowania, linków i obrazów."));

        if (isFaqQuestion)
        {
            return;
        }

        var level = heading.Level;
        if (level == 1)
        {
            Report(H1NotAllowed, heading, "Nagłówek # jest niedozwolony: tytuł materiału jest poza treścią. Zacznij od ##.");
            return;
        }

        if (level > LastHeadingLevel)
        {
            Report(HeadingLevelSkipped, heading, $"Najgłębszy dozwolony nagłówek to {Hashes(LastHeadingLevel)}.");
            return;
        }

        if (_previousHeadingLevel == 0 && level > FirstHeadingLevel)
        {
            Report(HeadingLevelSkipped, heading, $"Pierwszy nagłówek musi mieć poziom {Hashes(FirstHeadingLevel)}, a ma {Hashes(level)}.");
        }
        else if (_previousHeadingLevel > 0 && level > _previousHeadingLevel + 1)
        {
            Report(HeadingLevelSkipped, heading,
                $"Przeskoczony poziom nagłówka: po {Hashes(_previousHeadingLevel)} może być najwyżej {Hashes(_previousHeadingLevel + 1)}, a jest {Hashes(level)}.");
        }

        _previousHeadingLevel = level;
    }

    private void ValidateList(ListBlock list, int depth, ListKind kind)
    {
        if (depth > MaxListDepth)
        {
            Report(ListTooDeep, list, $"Listy można zagnieżdżać najwyżej na {MaxListDepth} poziomy.");
            return;
        }

        foreach (var item in Allowed(list))
        {
            if (kind == ListKind.Checklist)
            {
                ValidateChecklistItem((ListItemBlock)item);
                continue;
            }

            if (kind == ListKind.Steps)
            {
                ReportExtraStepImages((ListItemBlock)item);
            }

            // Kształt pozycji (jak w modelu wyjścia): tekst, potem najwyżej jedna lista zagnieżdżona i nic po niej.
            ListBlock? nestedList = null;
            foreach (var child in Allowed((ListItemBlock)item))
            {
                switch (child)
                {
                    case ParagraphBlock or ListBlock when nestedList is not null:
                        Report(InvalidBlockContent, child, "Po liście zagnieżdżonej pozycja nie może mieć dalszego tekstu ani drugiej listy.");
                        break;
                    case ParagraphBlock paragraph:
                        ValidateInlines(paragraph.Inline, kind == ListKind.Steps ? InlineRules.TextWithImages : InlineRules.Text);
                        break;
                    case ListBlock nested:
                        nestedList = nested;
                        ValidateList(nested, depth + 1, kind);
                        break;
                    default:
                        ReportMisplaced(child, "Pozycja listy może zawierać tylko tekst i listę zagnieżdżoną.");
                        break;
                }
            }
        }
    }

    private void ReportExtraStepImages(ListItemBlock item)
    {
        var second = item.OfType<ParagraphBlock>()
            .SelectMany(paragraph => paragraph.Inline?.Descendants<LinkInline>() ?? [])
            .Where(link => link.IsImage)
            .Skip(1)
            .FirstOrDefault();
        if (second is not null)
        {
            Report(InvalidBlockContent, second, "Krok może zawierać najwyżej jeden obraz.");
        }
    }

    private void ValidateChecklistItem(ListItemBlock item)
    {
        if (item.Count != 1 || item[0] is not ParagraphBlock paragraph || paragraph.Inline?.FirstChild is not TaskList task)
        {
            Report(InvalidBlockContent, item, "Pozycja listy do odhaczania ma postać „- [ ] tekst {#id}”.");
            return;
        }

        if (task.Checked)
        {
            Report(InvalidBlockContent, item, "Pozycje zapisuje się jako niezaznaczone „- [ ]”; stan odhaczenia zapisuje aplikacja.");
        }

        ValidateIdOnly(paragraph.GetMarkupAttributes(), paragraph, "Pozycja listy do odhaczania");
        ValidateInlines(paragraph.Inline, InlineRules.Text with { TaskListAllowed = true });
    }

    private void ValidateQuote(QuoteBlock quote)
    {
        foreach (var child in Allowed(quote))
        {
            ValidateTextParagraphOr(child, "Cytat „>” zawiera tylko tekst; cytat z autorem zapisuje się blokiem :::quote.");
        }
    }

    private void ValidateTable(Table table)
    {
        var columns = table.OfType<TableRow>().Select(row => row.Count).DefaultIfEmpty(0).Max();
        if (columns > MaxTableColumns)
        {
            Report(TableTooWide, table, $"Tabela może mieć najwyżej {MaxTableColumns} kolumny, a ma {columns}.");
        }

        foreach (var row in Allowed(table))
        {
            foreach (var cell in Allowed((TableRow)row))
            {
                foreach (var child in Allowed((TableCell)cell))
                {
                    ValidateTextParagraphOr(child, "Komórka tabeli zawiera tylko tekst.");
                }
            }
        }
    }

    // ---- Bloki specjalne ----

    private void ValidateSpecial(MarkupContainer container)
    {
        if (!container.IsClosed)
        {
            Report(UnclosedBlock, container, $"Blok :::{container.Name} nie ma zamknięcia „:::”.");
        }

        if (!BlockSpecs.All.TryGetValue(container.Name, out var spec))
        {
            Report(UnknownBlock, container, $"Nieznany blok „:::{container.Name}”. Dozwolone: {string.Join(", ", BlockSpecs.All.Keys.Order())}.");
            return;
        }

        ReportProblems(container.Attributes, container);
        RegisterId(container.Attributes.Id, container);
        ValidateFields(container, spec);

        var contentRule = $"Blok :::{spec.Name}";
        switch (spec.Content)
        {
            case BlockContent.Empty:
                if (container.Count > 0)
                {
                    Report(InvalidBlockContent, container[0], $"{contentRule} nie ma treści: po linii otwierającej od razu następuje „:::”.");
                }

                break;
            case BlockContent.ParagraphsAndLists:
                foreach (var child in Allowed(container))
                {
                    if (child is ListBlock list)
                    {
                        ValidateList(list, depth: 1, ListKind.Plain);
                    }
                    else
                    {
                        ValidateTextParagraphOr(child, $"{contentRule} zawiera tylko akapity i listy.");
                    }
                }

                break;
            case BlockContent.Paragraphs:
                foreach (var child in Allowed(container))
                {
                    ValidateTextParagraphOr(child, $"{contentRule} zawiera tylko akapit tekstu.");
                }

                break;
            case BlockContent.OrderedListWithImages:
                ValidateSingleListContent(container, ordered: true, ListKind.Steps, $"{contentRule} zawiera tylko listę numerowaną.");
                break;
            case BlockContent.BulletList:
                ValidateSingleListContent(container, ordered: false, ListKind.Plain, $"{contentRule} zawiera tylko listę punktowaną.");
                break;
            case BlockContent.ChecklistItems:
                ValidateSingleListContent(container, ordered: false, ListKind.Checklist, $"{contentRule} zawiera tylko pozycje „- [ ] tekst {{#id}}”.");
                break;
            case BlockContent.PlainMarkdown:
                ValidateFlow(container, insideSpecial: true);
                break;
            case BlockContent.FaqQuestions:
                ValidateFaq(container);
                break;
            case BlockContent.Images:
                ValidateGallery(container);
                break;
        }
    }

    private void ValidateFields(MarkupContainer container, BlockSpec spec)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, value) in container.Attributes.Fields)
        {
            var field = spec.Fields.FirstOrDefault(f => f.Name == key);
            if (field is null)
            {
                var allowed = spec.Fields.Length == 0
                    ? "Ten blok nie ma pól."
                    : $"Dozwolone pola: {string.Join(", ", spec.Fields.Select(f => f.Name))}.";
                Report(UnknownField, container, $"Blok :::{spec.Name} nie ma pola „{key}”. {allowed}");
                continue;
            }

            if (!seen.Add(key))
            {
                Report(InvalidFieldValue, container, $"Pole „{key}” podano więcej niż raz.");
                continue;
            }

            switch (field.Kind)
            {
                case FieldKind.Text when string.IsNullOrWhiteSpace(value):
                    Report(InvalidFieldValue, container, $"Pole „{key}” nie może być puste.");
                    break;
                case FieldKind.Code when !IsCode(value):
                    Report(InvalidCode, container, $"Niepoprawny kod „{value}” w polu „{key}”: {CodeRule}.");
                    break;
                case FieldKind.ExternalId when !ExternalId.TryParse(value, out _):
                    Report(InvalidCode, container, $"Niepoprawny identyfikator „{value}” w polu „{key}”: {ExternalIdRule}.");
                    break;
                case FieldKind.HttpsUrl when !IsHttpsUrl(value):
                    Report(InvalidFieldValue, container, $"Pole „{key}” musi być pełnym adresem https://…, a jest „{value}”.");
                    break;
                case FieldKind.Choice when !field.AllowedValues.Contains(value, StringComparer.Ordinal):
                    Report(InvalidFieldValue, container,
                        $"Pole „{key}” przyjmuje wartości: {string.Join(", ", field.AllowedValues)}; podano „{value}”.");
                    break;
            }
        }

        foreach (var field in spec.Fields.Where(f => f.Required && !seen.Contains(f.Name)))
        {
            Report(MissingField, container, $"Blok :::{spec.Name} wymaga pola „{field.Name}”.");
        }
    }

    private void ValidateSingleListContent(MarkupContainer container, bool ordered, ListKind kind, string rule)
    {
        foreach (var child in Allowed(container))
        {
            if (child is ListBlock list && list.IsOrdered == ordered)
            {
                ValidateList(list, depth: 1, kind);
            }
            else
            {
                ReportMisplaced(child, rule);
            }
        }
    }

    private void ValidateFaq(MarkupContainer container)
    {
        const string rule = "W bloku :::faq pytania zapisuje się jako „### Pytanie”, a pod każdym odpowiedź: akapity lub listy.";
        HeadingBlock? question = null;
        var answers = 0;

        foreach (var child in Allowed(container))
        {
            switch (child)
            {
                case HeadingBlock { Level: 3 } heading:
                    ReportUnansweredQuestion(question, answers);
                    ValidateHeading(heading, isFaqQuestion: true);
                    question = heading;
                    answers = 0;
                    break;
                case ParagraphBlock paragraph when question is not null && !IsSingleImage(paragraph, out _):
                    ValidateInlines(paragraph.Inline, InlineRules.Text);
                    answers++;
                    break;
                case ListBlock list when question is not null:
                    ValidateList(list, depth: 1, ListKind.Plain);
                    answers++;
                    break;
                default:
                    ReportMisplaced(child, rule);
                    break;
            }
        }

        if (question is null)
        {
            Report(InvalidBlockContent, container, "Blok :::faq musi zawierać co najmniej jedno pytanie „### Pytanie”.");
        }

        ReportUnansweredQuestion(question, answers);
    }

    private void ReportUnansweredQuestion(HeadingBlock? question, int answers)
    {
        if (question is not null && answers == 0)
        {
            Report(InvalidBlockContent, question, "Pytanie w bloku :::faq nie ma odpowiedzi.");
        }
    }

    private void ValidateGallery(MarkupContainer container)
    {
        var images = 0;
        foreach (var child in Allowed(container))
        {
            if (child is ParagraphBlock { Inline: { } inlines } && IsImagesOnly(inlines))
            {
                foreach (var image in inlines.OfType<LinkInline>())
                {
                    ValidateImage(image);
                    images++;
                }
            }
            else
            {
                ReportMisplaced(child, "Blok :::gallery zawiera tylko obrazy, każdy w osobnej linii.");
            }
        }

        if (images is < BlockSpecs.GalleryMinImages or > BlockSpecs.GalleryMaxImages)
        {
            Report(GallerySize, container,
                $"Galeria musi mieć od {BlockSpecs.GalleryMinImages} do {BlockSpecs.GalleryMaxImages} obrazów, a ma {images}.");
        }
    }

    // ---- Tekst ----

    private void ValidateInlines(ContainerInline? container, InlineRules rules)
    {
        if (container is null)
        {
            return;
        }

        foreach (var inline in Allowed(container))
        {
            switch (inline)
            {
                case LiteralInline or LineBreakInline:
                    break;
                case TaskList when rules.TaskListAllowed:
                    break;
                case TaskList:
                    Report(InlineNotAllowed, inline, "Pole do odhaczania „[ ]” jest dozwolone tylko w bloku :::checklist.");
                    break;
                case LinkDelimiterInline unmatchedBracket:
                    // Markdig zostawia niesparowany „[” jako węzeł z dalszym tekstem w środku; to zwykły tekst.
                    ValidateInlines(unmatchedBracket, rules);
                    break;
                case EmphasisInline or LinkInline or MalformedLinkInline when rules.PlainTextRule is { } plainTextRule:
                    Report(InlineNotAllowed, inline, plainTextRule);
                    break;
                case EmphasisInline { DelimiterChar: '*' } emphasis:
                    ValidateInlines(emphasis, rules);
                    break;
                case EmphasisInline:
                    Report(InlineNotAllowed, inline, "Dozwolone formatowanie to tylko **pogrubienie** i *kursywa*.");
                    break;
                case LinkInline or MalformedLinkInline when rules.InsideLink:
                    Report(InlineNotAllowed, inline, "Tekst linku nie może zawierać linku ani obrazu.");
                    break;
                case LinkInline { IsImage: true } image when rules.ImagesAllowed:
                    ValidateImage(image);
                    break;
                case LinkInline { IsImage: true }:
                    Report(InlineNotAllowed, inline, "Obraz stoi w osobnym akapicie, nie w środku tekstu.");
                    break;
                case LinkInline link:
                    ValidateLinkTarget(link.Url, link);
                    ValidateInlines(link, rules with { InsideLink = true });
                    break;
                case MalformedLinkInline malformed:
                    if (ValidateLinkTarget(malformed.Target, malformed))
                    {
                        Report(InlineNotAllowed, malformed, $"Niepoprawny zapis linku do „{malformed.Target}”; link zapisuje się jako [tekst](cel).");
                    }

                    break;
                default:
                    var (code, message) = AllowedNodes.Reject(inline);
                    Report(code, inline, message);
                    break;
            }
        }
    }

    /// <returns><c>true</c>, gdy cel jest poprawny; w przeciwnym razie błąd jest już zgłoszony.</returns>
    private bool ValidateLinkTarget(string? target, Inline link)
    {
        target ??= "";
        if (target.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
        {
            if (IsHttpsUrl(target))
            {
                return true;
            }

            Report(LinkSchemeNotAllowed, link, $"Niepoprawny adres linku „{target}”.");
            return false;
        }

        foreach (var prefix in LinkCodePrefixes)
        {
            if (target.StartsWith(prefix, StringComparison.Ordinal))
            {
                var code = target[prefix.Length..];
                if (IsCode(code))
                {
                    return true;
                }

                Report(InvalidCode, link, $"Niepoprawny kod „{code}” w linku {prefix}: {CodeRule}.");
                return false;
            }
        }

        Report(LinkSchemeNotAllowed, link,
            $"Niedozwolony cel linku „{target}”. Link prowadzi do https:, content:kod, cite:kod albo term:kod.");
        return false;
    }

    private void ValidateImage(LinkInline image)
    {
        var url = image.Url ?? "";
        if (!url.StartsWith(MediaPrefix, StringComparison.Ordinal))
        {
            Report(ImageUrlNotAllowed, image, $"Obraz wskazuje się identyfikatorem z rejestru mediów: ![opis](media:id), nie adresem „{url}”.");
        }
        else if (url[MediaPrefix.Length..] is var id && !ExternalId.TryParse(id, out _))
        {
            Report(InvalidCode, image, $"Niepoprawny identyfikator „{id}” w obrazie media:: {ExternalIdRule}.");
        }

        if (!image.Descendants<LiteralInline>().Any(literal => !literal.Content.IsEmptyOrWhitespace()))
        {
            Report(ImageAltMissing, image, "Obraz musi mieć tekst alternatywny: ![opis](media:id).");
        }

        ValidateInlines(image, InlineRules.Plain("Tekst alternatywny obrazu to zwykły tekst bez formatowania i linków."));
    }

    // ---- Id, pola, raportowanie ----

    private void ValidateIdOnly(MarkupAttributes? attributes, MarkdownObject node, string what)
    {
        if (attributes is null)
        {
            return;
        }

        ReportProblems(attributes, node);
        RegisterId(attributes.Id, node);
        foreach (var (key, _) in attributes.Fields)
        {
            Report(UnknownField, node, $"{what} przyjmuje tylko identyfikator {{#id}}, a nie pole „{key}”.");
        }
    }

    private void RegisterId(string? id, MarkdownObject node)
    {
        if (id is null)
        {
            return;
        }

        if (!IsCode(id))
        {
            Report(InvalidId, node, $"Niepoprawny identyfikator „{id}”: {CodeRule}.");
        }
        else if (!_ids.Add(id))
        {
            Report(DuplicateId, node, $"Identyfikator „{id}” jest już użyty wcześniej w treści.");
        }
    }

    private void ReportProblems(MarkupAttributes attributes, MarkdownObject node)
    {
        foreach (var (code, message) in attributes.Problems)
        {
            Report(code, node, message);
        }
    }

    private void ValidateTextParagraphOr(Block block, string rule)
    {
        if (block is ParagraphBlock paragraph && !IsSingleImage(paragraph, out _))
        {
            ValidateInlines(paragraph.Inline, InlineRules.Text);
        }
        else
        {
            ReportMisplaced(block, rule);
        }
    }

    /// <summary>Dozwolony typ bloku w niedozwolonym miejscu.</summary>
    private void ReportMisplaced(Block block, string rule)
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

    private IEnumerable<Block> Allowed(ContainerBlock parent)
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

    private IEnumerable<Inline> Allowed(ContainerInline parent)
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

    private void Report(string code, MarkdownObject node, string message) => _errors.Add(new(code, node.Line + 1, message));

    // ---- Pomocnicze ----

    /// <summary>Akapit, który jest samym obrazem (blok obrazu).</summary>
    internal static bool IsSingleImage(ParagraphBlock paragraph, out LinkInline image)
    {
        image = null!;
        var meaningful = paragraph.Inline?.Where(inline => !IsBlank(inline)).Take(2).ToList();
        if (meaningful is [LinkInline { IsImage: true } single])
        {
            image = single;
            return true;
        }

        return false;
    }

    private static bool IsImagesOnly(ContainerInline inlines) =>
        inlines.Any(inline => inline is LinkInline { IsImage: true })
        && inlines.All(inline => inline is LinkInline { IsImage: true } or LineBreakInline || IsBlank(inline));

    private static bool IsBlank(Inline inline) => inline is LiteralInline literal && literal.Content.IsEmptyOrWhitespace();

    private static bool IsHttpsUrl(string value) =>
        !value.Any(char.IsWhiteSpace)
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Length > 0;

    private static string Hashes(int level) => new('#', level);

    private enum ListKind
    {
        Plain,
        Steps,
        Checklist,
    }

    /// <param name="PlainTextRule">Gdy ustawione: tylko zwykły tekst, a to komunikat błędu.</param>
    private readonly record struct InlineRules(string? PlainTextRule, bool ImagesAllowed, bool InsideLink, bool TaskListAllowed)
    {
        public static InlineRules Text => new(null, false, false, false);
        public static InlineRules TextWithImages => Text with { ImagesAllowed = true };
        public static InlineRules Plain(string rule) => Text with { PlainTextRule = rule };
    }
}
