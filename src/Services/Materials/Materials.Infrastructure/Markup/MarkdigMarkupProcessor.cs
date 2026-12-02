using Materials.Domain.Markup;

namespace Materials.Infrastructure.Markup;

/// <summary>Procesor treści na parserze Markdig (<see cref="MarkupProcessor"/>) — implementacja portu domeny.</summary>
internal sealed class MarkdigMarkupProcessor : IMarkupProcessor
{
    public MarkupResult Process(string markdown) => MarkupProcessor.Process(markdown);
}
