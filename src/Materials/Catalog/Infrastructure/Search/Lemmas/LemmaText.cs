using Materials.Catalog.Infrastructure.Search.Text;

namespace Materials.Catalog.Infrastructure.Search.Lemmas;

/// <summary>Tekst pól <c>titleLemmas</c>/<c>bodyLemmas</c>: każde słowo zastąpione wszystkimi jego lematami, słowo nieznane bez zmian.</summary>
public static class LemmaText
{
    public static string Of(string text, ILemmatizer lemmatizer)
        => string.Join(' ', Words.Split(text)
            .Select(word => lemmatizer.Lemmas(word) is { Count: > 0 } lemmas ? string.Join(' ', lemmas) : word));
}
