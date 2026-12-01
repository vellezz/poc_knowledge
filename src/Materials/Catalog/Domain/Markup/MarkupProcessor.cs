using Markdig;
using Markdig.Syntax;
using Materials.Catalog.Domain.Markup.Ids;
using Materials.Catalog.Domain.Markup.Model;
using Materials.Catalog.Domain.Markup.Output;
using Materials.Catalog.Domain.Markup.Parsing;
using Materials.Catalog.Domain.Markup.Validation;

namespace Materials.Catalog.Domain.Markup;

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

        try
        {
            return Produce(markdown, document);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Walidator przepuścił coś, czego model wyjścia nie umie zapisać (rozjazd reguł). Zapis jest blokowany
            // błędem zamiast wyjątku, a wyjątek nie jest gubiony po cichu w samym budowaniu modelu.
            return Invalid(markdown,
                new MarkupError(MarkupErrorCodes.InternalError, 1, "Nie udało się przetworzyć treści. Zgłoś ten błąd administratorowi serwisu."));
        }
    }

    private static MarkupResult Produce(string markdown, MarkdownDocument document)
    {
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
