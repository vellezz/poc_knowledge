using System.Collections.Concurrent;
using Morfologik.Stemming.Polish;

namespace Materials.Catalog.Infrastructure.Search.Lemmas;

/// <summary>
/// Lematyzator słownikowy języka polskiego (Morfologik, słownik w pakiecie <c>Morfologik.Polish</c>). Rozpoznaje także
/// formy nieregularne („psa” → „pies”, „ludzie” → „człowiek”).
/// </summary>
/// <remarks>
/// <see cref="PolishStemmer"/> nie jest bezpieczny dla wątków, a zwracane przez niego obiekty są nadpisywane przy
/// kolejnym wyszukaniu. Dlatego instancje są w puli (słownik jest statyczny i wspólny, sama instancja jest lekka),
/// a lematy są kopiowane do łańcuchów, zanim instancja wróci do puli. Odczyty skrótów (znacznik <c>brev</c>,
/// np. „sen.” → „senator”) nie są lematami.
/// </remarks>
public sealed class MorfologikPolishLemmatizer : ILemmatizer
{
    private const int MaxWordLength = 64;

    private readonly ConcurrentBag<PolishStemmer> _pool = [];

    public IReadOnlyList<string> Lemmas(string word)
    {
        if (string.IsNullOrWhiteSpace(word) || word.Length > MaxWordLength)
        {
            return [];
        }

        var lower = word.ToLowerInvariant();
        var stemmer = _pool.TryTake(out var pooled) ? pooled : new PolishStemmer();
        try
        {
            var lemmas = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var data in stemmer.Lookup(lower))
            {
                var tag = data.GetTag()?.ToString();
                if (tag is not null && tag.StartsWith("brev", StringComparison.Ordinal))
                {
                    continue;
                }

                var stem = data.GetStem()?.ToString();
                if (!string.IsNullOrEmpty(stem))
                {
                    lemmas.Add(stem.ToLowerInvariant());
                }
            }

            return [.. lemmas];
        }
        finally
        {
            _pool.Add(stemmer);
        }
    }
}
