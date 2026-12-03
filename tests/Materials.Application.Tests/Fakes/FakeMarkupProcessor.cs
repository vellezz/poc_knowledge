using Materials.Domain.Markup;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeMarkupProcessor : IMarkupProcessor
{
    public MarkupResult Process(string markdown) => new(true, [], markdown, "{}", markdown, [], [], [], []);
}
