using Materials.Domain.Codes;

namespace Materials.Infrastructure.Search.Lemmas;

public sealed class LemmatizerRegistry
{
    private readonly Lazy<ILemmatizer> _polish = new(() => new MorfologikPolishLemmatizer());

    public ILemmatizer? For(LanguageCode language) => language.Value switch
    {
        "pl" => _polish.Value,
        _ => null,
    };
}
