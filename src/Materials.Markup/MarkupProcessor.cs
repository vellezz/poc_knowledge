using Markdig;
using Markdig.Syntax;
using Materials.Markup.Parsing;
using Materials.Markup.Validation;

namespace Materials.Markup;

public static class MarkupProcessor
{
    public const int FormatVersion = 1;
    public const int SchemaVersion = 1;
    public const int MaxBodyLength = 1_000_000; // znaków

    public static MarkupResult Process(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return new MarkupResult(true, []);
        }

        if (markdown.Length > MaxBodyLength)
        {
            return new MarkupResult(false,
            [
                new MarkupError(MarkupErrorCodes.BodyTooLarge, 1, $"Treść ma {markdown.Length} znaków; dozwolone jest najwyżej {MaxBodyLength}."),
            ]);
        }

        MarkdownDocument document;
        try
        {
            document = Markdown.Parse(markdown, MarkdownPipelineFactory.Pipeline);
        }
        catch (ArgumentException)
        {
            // Markdig przerywa parsowanie zbyt głęboko zagnieżdżonej treści (limit chroni przed przepełnieniem stosu).
            return new MarkupResult(false,
            [
                new MarkupError(MarkupErrorCodes.InvalidBlockContent, 1, "Treść jest zbyt głęboko zagnieżdżona, żeby ją przetworzyć."),
            ]);
        }

        var errors = SyntaxValidator.Validate(document);
        return new MarkupResult(errors.Count == 0, errors);
    }
}
