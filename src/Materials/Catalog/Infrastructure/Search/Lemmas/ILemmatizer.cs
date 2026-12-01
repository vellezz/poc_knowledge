namespace Materials.Catalog.Infrastructure.Search.Lemmas;

/// <summary>Lematyzator języka (D14): formy podstawowe słowa. Implementacje są bezpieczne dla wielu wątków.</summary>
public interface ILemmatizer
{
    /// <summary>Formy podstawowe, małymi literami, bez powtórzeń, posortowane porządkowo; pusta lista = słowo nieznane.</summary>
    IReadOnlyList<string> Lemmas(string word);
}

/// <summary>Lematyzator „pusty” dla języków bez odmiany w wyszukiwaniu: każde słowo jest nieznane.</summary>
public sealed class NoLemmatizer : ILemmatizer
{
    public static readonly NoLemmatizer Instance = new();

    private NoLemmatizer()
    {
    }

    public IReadOnlyList<string> Lemmas(string word) => [];
}
