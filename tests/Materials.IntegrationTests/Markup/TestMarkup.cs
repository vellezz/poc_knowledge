using Materials.Domain.Markup;
using Materials.Infrastructure.Markup;
using Microsoft.Extensions.Logging.Abstractions;

namespace Materials.IntegrationTests.Markup;

internal static class TestMarkup
{
    private static readonly MarkdigMarkupProcessor Processor = new(NullLogger<MarkdigMarkupProcessor>.Instance);

    public static MarkupResult Process(string markdown) => Processor.Process(markdown);
}
