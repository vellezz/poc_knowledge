using Materials.Domain.Markup;

namespace Materials.Infrastructure.Markup;

internal sealed class MarkdigMarkupProcessor : IMarkupProcessor
{
    public MarkupResult Process(string markdown) => MarkupProcessor.Process(markdown);
}
