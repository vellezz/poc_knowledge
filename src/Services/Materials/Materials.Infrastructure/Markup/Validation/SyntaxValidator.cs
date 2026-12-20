using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Parsing;
using static Materials.Infrastructure.Markup.MarkupErrorCodes;

namespace Materials.Infrastructure.Markup.Validation;

// The flow of a document and of its special blocks; the rules of single elements live in the collaborators.
internal sealed class SyntaxValidator
{
    private readonly SyntaxErrors _errors = new();
    private readonly AttributeValidator _attributes;
    private readonly InlineValidator _inlines;
    private readonly BlockValidator _blocks;

    private SyntaxValidator()
    {
        _attributes = new AttributeValidator(_errors);
        _inlines = new InlineValidator(_errors);
        _blocks = new BlockValidator(_errors, _attributes, _inlines);
    }

    public static IReadOnlyList<MarkupError> Validate(MarkdownDocument document)
    {
        var validator = new SyntaxValidator();
        validator.ValidateFlow(document, insideSpecial: false);
        validator.ValidatePlaceLinks();
        return validator._errors.InDocumentOrder();
    }

    // A link may stand before its place, so the places are known only after the whole text.
    private void ValidatePlaceLinks()
    {
        foreach (var (id, link) in _inlines.PlaceLinks.Where(target => !_attributes.HasId(target.Id)))
        {
            _errors.Report(LinkPlaceMissing, link, $"Link prowadzi do miejsca „#{id}”, którego nie ma w treści.");
        }
    }

    private void ValidateFlow(ContainerBlock parent, bool insideSpecial)
    {
        foreach (var block in _errors.Allowed(parent))
        {
            switch (block)
            {
                case MarkupContainer container when insideSpecial:
                    _errors.Report(NestedBlock, container, $"Bloku :::{container.Name} nie można umieścić w innym bloku specjalnym.");
                    break;
                case MarkupContainer container:
                    ValidateSpecial(container);
                    break;
                case HeadingBlock heading:
                    _blocks.ValidateHeading(heading);
                    break;
                case ParagraphBlock paragraph when InlineValidator.IsSingleImage(paragraph, out var image):
                    _inlines.ValidateImage(image);
                    break;
                case ParagraphBlock paragraph:
                    _inlines.Validate(paragraph.Inline, InlineRules.Text);
                    break;
                case ListBlock list:
                    _blocks.ValidateList(list, depth: 1, ListKind.Plain);
                    break;
                case QuoteBlock quote:
                    _blocks.ValidateQuote(quote);
                    break;
                case ThematicBreakBlock:
                    break;
                case Table table:
                    _blocks.ValidateTable(table);
                    break;
                default:
                    _errors.ReportMisplaced(block, "Ten element nie może stać w tym miejscu.");
                    break;
            }
        }
    }

    private void ValidateSpecial(MarkupContainer container)
    {
        if (!container.IsClosed)
        {
            _errors.Report(UnclosedBlock, container, $"Blok :::{container.Name} nie ma zamknięcia „:::”.");
        }

        if (!BlockSpecs.All.TryGetValue(container.Name, out var spec))
        {
            _errors.Report(UnknownBlock, container, $"Nieznany blok „:::{container.Name}”. Dozwolone: {string.Join(", ", BlockSpecs.All.Keys.Order())}.");
            return;
        }

        _attributes.ValidateContainer(container, spec);

        var contentRule = $"Blok :::{spec.Name}";
        switch (spec.Content)
        {
            case BlockContent.Empty:
                if (container.Count > 0)
                {
                    _errors.Report(InvalidBlockContent, container[0], $"{contentRule} nie ma treści: po linii otwierającej od razu następuje „:::”.");
                }

                break;
            case BlockContent.ParagraphsAndLists:
                foreach (var child in _errors.Allowed(container))
                {
                    if (child is ListBlock list)
                    {
                        _blocks.ValidateList(list, depth: 1, ListKind.Plain);
                    }
                    else
                    {
                        _blocks.ValidateTextParagraphOr(child, $"{contentRule} zawiera tylko akapity i listy.");
                    }
                }

                break;
            case BlockContent.Paragraphs:
                foreach (var child in _errors.Allowed(container))
                {
                    _blocks.ValidateTextParagraphOr(child, $"{contentRule} zawiera tylko akapit tekstu.");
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

    private void ValidateSingleListContent(MarkupContainer container, bool ordered, ListKind kind, string rule)
    {
        foreach (var child in _errors.Allowed(container))
        {
            if (child is ListBlock list && list.IsOrdered == ordered)
            {
                _blocks.ValidateList(list, depth: 1, kind);
            }
            else
            {
                _errors.ReportMisplaced(child, rule);
            }
        }
    }

    private void ValidateFaq(MarkupContainer container)
    {
        const string rule = "W bloku :::faq pytania zapisuje się jako „### Pytanie”, a pod każdym odpowiedź: akapity lub listy.";
        HeadingBlock? question = null;
        var answers = 0;

        foreach (var child in _errors.Allowed(container))
        {
            switch (child)
            {
                case HeadingBlock { Level: 3 } heading:
                    ReportUnansweredQuestion(question, answers);
                    _blocks.ValidateHeading(heading, isFaqQuestion: true);
                    question = heading;
                    answers = 0;
                    break;
                case ParagraphBlock paragraph when question is not null && !InlineValidator.IsSingleImage(paragraph, out _):
                    _inlines.Validate(paragraph.Inline, InlineRules.Text);
                    answers++;
                    break;
                case ListBlock list when question is not null:
                    _blocks.ValidateList(list, depth: 1, ListKind.Plain);
                    answers++;
                    break;
                default:
                    _errors.ReportMisplaced(child, rule);
                    break;
            }
        }

        if (question is null)
        {
            _errors.Report(InvalidBlockContent, container, "Blok :::faq musi zawierać co najmniej jedno pytanie „### Pytanie”.");
        }

        ReportUnansweredQuestion(question, answers);
    }

    private void ReportUnansweredQuestion(HeadingBlock? question, int answers)
    {
        if (question is not null && answers == 0)
        {
            _errors.Report(InvalidBlockContent, question, "Pytanie w bloku :::faq nie ma odpowiedzi.");
        }
    }

    private void ValidateGallery(MarkupContainer container)
    {
        var images = 0;
        foreach (var child in _errors.Allowed(container))
        {
            if (child is ParagraphBlock { Inline: { } inlines } && InlineValidator.IsImagesOnly(inlines))
            {
                foreach (var image in inlines.OfType<LinkInline>())
                {
                    _inlines.ValidateImage(image);
                    images++;
                }
            }
            else
            {
                _errors.ReportMisplaced(child, "Blok :::gallery zawiera tylko obrazy, każdy w osobnej linii.");
            }
        }

        if (images is < BlockSpecs.GalleryMinImages or > BlockSpecs.GalleryMaxImages)
        {
            _errors.Report(GallerySize, container,
                $"Galeria musi mieć od {BlockSpecs.GalleryMinImages} do {BlockSpecs.GalleryMaxImages} obrazów, a ma {images}.");
        }
    }
}
