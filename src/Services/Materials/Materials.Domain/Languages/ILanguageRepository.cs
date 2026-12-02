using Materials.Domain.Codes;

namespace Materials.Domain.Languages;

/// <summary>Słownik języków.</summary>
public interface ILanguageRepository
{
    /// <summary>Wpis do zmiany (śledzony przez jednostkę pracy) albo <c>null</c>.</summary>
    Task<Language?> FindAsync(LanguageCode code, CancellationToken ct);

    void Add(Language language);

    void Remove(Language language);

    /// <summary>Czy w języku jest wersja materiału albo kursu, tag, osoba albo nieusunięte pojęcie.</summary>
    Task<bool> IsInUseAsync(Language language, CancellationToken ct);

    /// <summary>Czy serwer bazy zna kolację (zapytania sortujące tytuły jej użyją).</summary>
    Task<bool> CollationExistsAsync(Collation collation, CancellationToken ct);
}
