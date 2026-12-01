namespace Materials.Catalog.Domain.Terms;

/// <summary>Pojęcia. Klucz (kod, język) jest porównywany tak, jak porównuje go baza, także gdy pochodzi wprost z adresu żądania.</summary>
public interface ITermRepository
{
    /// <summary>Nieusunięte pojęcie do zmiany (śledzone przez jednostkę pracy) albo <c>null</c>.</summary>
    Task<Term?> FindAsync(string code, string language, CancellationToken ct);

    /// <summary>Pojęcie do zmiany także wtedy, gdy jest usunięte (indeks unikalny obejmuje usunięte wpisy).</summary>
    Task<Term?> FindIncludingDeletedAsync(string code, string language, CancellationToken ct);

    void Add(Term term);

    /// <summary>Czy pojęcie wskazuje opublikowana wersja nieusuniętego materiału w języku pojęcia.</summary>
    Task<bool> IsUsedByPublishedVersionAsync(Term term, CancellationToken ct);
}
