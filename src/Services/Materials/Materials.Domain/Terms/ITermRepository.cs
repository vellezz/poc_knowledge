using Materials.Domain.Codes;

namespace Materials.Domain.Terms;

/// <summary>Pojęcia: wpis na kod i język.</summary>
public interface ITermRepository
{
    /// <summary>Nieusunięte pojęcie do zmiany (śledzone przez jednostkę pracy) albo <c>null</c>.</summary>
    Task<Term?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct);

    /// <summary>Pojęcie do zmiany także wtedy, gdy jest usunięte (indeks unikalny obejmuje usunięte wpisy).</summary>
    Task<Term?> FindIncludingDeletedAsync(DictionaryCode code, LanguageCode language, CancellationToken ct);

    void Add(Term term);

    /// <summary>Czy pojęcie wskazuje opublikowana wersja nieusuniętego materiału w języku pojęcia.</summary>
    Task<bool> IsUsedByPublishedVersionAsync(Term term, CancellationToken ct);
}
