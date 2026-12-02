using Materials.Domain.Markup;

namespace Materials.Application.Tests.Fakes;

/// <summary>Procesor treści testów: każda treść jest poprawna, bez odwołań i mediów.</summary>
internal sealed class FakeMarkupProcessor : IMarkupProcessor
{
    public MarkupResult Process(string markdown) => new(true, [], markdown, "{}", markdown, [], [], []);
}
