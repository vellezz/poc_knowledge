using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Materials.Infrastructure.Markup.Parsing;
using static Materials.Infrastructure.Markup.MarkupErrorCodes;

namespace Materials.Infrastructure.Markup.Validation;

internal sealed class BlockValidator(SyntaxErrors errors, AttributeValidator attributes, InlineValidator inlines)
{
    private const int MaxListDepth = 2;
    private const int MaxTableColumns = 3;
    private const int FirstHeadingLevel = 2;
    private const int LastHeadingLevel = 5;

    private int _previousHeadingLevel;

    public void ValidateHeading(HeadingBlock heading, bool isFaqQuestion = false)
    {
        attributes.ValidateIdOnly(heading.GetMarkupAttributes(), heading, "Nagłówek");
        inlines.Validate(heading.Inline, InlineRules.Plain("Nagłówek to zwykły tekst — bez formatowania, linków i obrazów."));

        if (isFaqQuestion)
        {
            return;
        }

        var level = heading.Level;
        if (level == 1)
        {
            errors.Report(H1NotAllowed, heading, "Nagłówek # jest niedozwolony: tytuł materiału jest poza treścią. Zacznij od ##.");
            return;
        }

        if (level > LastHeadingLevel)
        {
            errors.Report(HeadingLevelSkipped, heading, $"Najgłębszy dozwolony nagłówek to {Hashes(LastHeadingLevel)}.");
            return;
        }

        if (_previousHeadingLevel == 0 && level > FirstHeadingLevel)
        {
            errors.Report(HeadingLevelSkipped, heading, $"Pierwszy nagłówek musi mieć poziom {Hashes(FirstHeadingLevel)}, a ma {Hashes(level)}.");
        }
        else if (_previousHeadingLevel > 0 && level > _previousHeadingLevel + 1)
        {
            errors.Report(HeadingLevelSkipped, heading,
                $"Przeskoczony poziom nagłówka: po {Hashes(_previousHeadingLevel)} może być najwyżej {Hashes(_previousHeadingLevel + 1)}, a jest {Hashes(level)}.");
        }

        _previousHeadingLevel = level;
    }

    public void ValidateList(ListBlock list, int depth, ListKind kind)
    {
        if (depth > MaxListDepth)
        {
            errors.Report(ListTooDeep, list, $"Listy można zagnieżdżać najwyżej na {MaxListDepth} poziomy.");
            return;
        }

        foreach (var item in errors.Allowed(list))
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

            ListBlock? nestedList = null;
            foreach (var child in errors.Allowed((ListItemBlock)item))
            {
                switch (child)
                {
                    case ParagraphBlock or ListBlock when nestedList is not null:
                        errors.Report(InvalidBlockContent, child, "Po liście zagnieżdżonej pozycja nie może mieć dalszego tekstu ani drugiej listy.");
                        break;
                    case ParagraphBlock paragraph:
                        inlines.Validate(paragraph.Inline, kind == ListKind.Steps ? InlineRules.TextWithImages : InlineRules.Text);
                        break;
                    case ListBlock nested:
                        nestedList = nested;
                        ValidateList(nested, depth + 1, kind);
                        break;
                    default:
                        errors.ReportMisplaced(child, "Pozycja listy może zawierać tylko tekst i listę zagnieżdżoną.");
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
            errors.Report(InvalidBlockContent, second, "Krok może zawierać najwyżej jeden obraz.");
        }
    }

    private void ValidateChecklistItem(ListItemBlock item)
    {
        if (item.Count != 1 || item[0] is not ParagraphBlock paragraph || paragraph.Inline?.FirstChild is not TaskList task)
        {
            errors.Report(InvalidBlockContent, item, "Pozycja listy do odhaczania ma postać „- [ ] tekst {#id}”.");
            return;
        }

        if (task.Checked)
        {
            errors.Report(InvalidBlockContent, item, "Pozycje zapisuje się jako niezaznaczone „- [ ]”; stan odhaczenia zapisuje aplikacja.");
        }

        attributes.ValidateIdOnly(paragraph.GetMarkupAttributes(), paragraph, "Pozycja listy do odhaczania");
        inlines.Validate(paragraph.Inline, InlineRules.Text with { TaskListAllowed = true });
    }

    public void ValidateQuote(QuoteBlock quote)
    {
        foreach (var child in errors.Allowed(quote))
        {
            ValidateTextParagraphOr(child, "Cytat „>” zawiera tylko tekst; cytat z autorem zapisuje się blokiem :::quote.");
        }
    }

    public void ValidateTable(Table table)
    {
        var columns = table.OfType<TableRow>().Select(row => row.Count).DefaultIfEmpty(0).Max();
        if (columns > MaxTableColumns)
        {
            errors.Report(TableTooWide, table, $"Tabela może mieć najwyżej {MaxTableColumns} kolumny, a ma {columns}.");
        }

        foreach (var row in errors.Allowed(table))
        {
            foreach (var cell in errors.Allowed((TableRow)row))
            {
                foreach (var child in errors.Allowed((TableCell)cell))
                {
                    ValidateTextParagraphOr(child, "Komórka tabeli zawiera tylko tekst.");
                }
            }
        }
    }

    public void ValidateTextParagraphOr(Block block, string rule)
    {
        if (block is ParagraphBlock paragraph && !InlineValidator.IsSingleImage(paragraph, out _))
        {
            inlines.Validate(paragraph.Inline, InlineRules.Text);
        }
        else
        {
            errors.ReportMisplaced(block, rule);
        }
    }

    private static string Hashes(int level) => new('#', level);
}
