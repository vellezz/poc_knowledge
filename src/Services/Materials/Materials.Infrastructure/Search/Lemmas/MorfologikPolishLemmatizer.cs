using System.Collections.Concurrent;
using Morfologik.Stemming.Polish;

namespace Materials.Infrastructure.Search.Lemmas;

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
