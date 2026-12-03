using Markdig;
using Markdig.Syntax;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Ids;
using Materials.Infrastructure.Markup.Model;
using Materials.Infrastructure.Markup.Output;
using Materials.Infrastructure.Markup.Parsing;
using Materials.Infrastructure.Markup.Validation;
using Microsoft.Extensions.Logging;

namespace Materials.Infrastructure.Markup;

internal sealed class MarkdigMarkupProcessor(ILogger<MarkdigMarkupProcessor> logger) : IMarkupProcessor
{
    public const int MaxBodyLength = 1_000_000; // znaków

    public MarkupResult Process(string markdown)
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
            logger.LogError(exception, "Markup that passed validation could not be processed");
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
            collected.Citations,
            collected.MediaIds,
            collected.ChecklistItems);
    }

    private static MarkupResult Invalid(string markdown, params MarkupError[] errors) =>
        new(false, errors, markdown, "", "", [], [], [], []);
}
