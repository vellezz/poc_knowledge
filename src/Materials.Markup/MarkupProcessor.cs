using Markdig;
using Markdig.Syntax;
using Materials.Markup.Ids;
using Materials.Markup.Model;
using Materials.Markup.Output;
using Materials.Markup.Parsing;
using Materials.Markup.Validation;

namespace Materials.Markup;

public static class MarkupProcessor
{
    public const int FormatVersion = 1;
    public const int SchemaVersion = 1;
    public const int MaxBodyLength = 1_000_000; // znaków

    /// <summary>
    /// Parsowanie i walidacja, potem — tylko dla poprawnej treści — nadanie brakujących id, <c>BodyJson</c>,
    /// <c>BodyText</c> i spisy. Dla niepoprawnej: niezmienione wejście, puste wyjście i lista błędów.
    /// </summary>
    public static MarkupResult Process(string markdown)
    {
        markdown ??= "";

        if (markdown.Length > MaxBodyLength)
        {
            return Invalid(markdown,
                new MarkupError(MarkupErrorCodes.BodyTooLarge, 1, $"Treść ma {markdown.Length} znaków; dozwolone jest najwyżej {MaxBodyLength}."));
        }

        MarkdownDocument document;
        try
        {
            document = Markdown.Parse(markdown, MarkdownPipelineFactory.Pipeline);
        }
        catch (ArgumentException)
        {
            // Markdig przerywa parsowanie zbyt głęboko zagnieżdżonej treści (limit chroni przed przepełnieniem stosu).
            return Invalid(markdown,
                new MarkupError(MarkupErrorCodes.InvalidBlockContent, 1, "Treść jest zbyt głęboko zagnieżdżona, żeby ją przetworzyć."));
        }

        var errors = SyntaxValidator.Validate(document);
        if (errors.Count > 0)
        {
            return Invalid(markdown, [.. errors]);
        }

        var ids = IdAssigner.Assign(markdown, document);
        var blocks = BlockModelBuilder.Build(document, ids);
        var collected = ReferenceCollector.Collect(blocks);
        return new MarkupResult(
            true,
            [],
            ids.Markdown,
            BodyJsonWriter.Write(blocks),
            BodyTextWriter.Write(blocks),
            collected.References,
            collected.MediaCodes,
            collected.ChecklistItems);
    }

    private static MarkupResult Invalid(string markdown, params MarkupError[] errors) =>
        new(false, errors, markdown, "", "", [], [], []);
}
