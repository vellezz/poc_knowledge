using Materials.Domain.Codes;

namespace Materials.Infrastructure.Search.Lemmas;

/// <summary>
/// Lematyzator dobierany po kodzie języka (D14): <c>pl</c> → Morfologik, każdy inny język → brak (samo wyszukiwanie
/// silnika: literówki i prefiksy). Lematyzator powstaje raz, przy pierwszym użyciu; rejestr jest singletonem.
/// </summary>
public sealed class LemmatizerRegistry
{
    private readonly Lazy<ILemmatizer> _polish = new(() => new MorfologikPolishLemmatizer());

    public ILemmatizer? For(LanguageCode language) => language.Value switch
    {
        "pl" => _polish.Value,
        _ => null,
    };
}
