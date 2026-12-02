using Materials.Domain.Codes;

namespace Materials.Domain.Persons;

/// <summary>Osoby: wpis na kod i język.</summary>
public interface IPersonRepository
{
    /// <summary>Osoba do zmiany (śledzona przez jednostkę pracy) albo <c>null</c>.</summary>
    Task<Person?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct);

    void Add(Person person);

    void Remove(Person person);

    /// <summary>Czy osobę ma wersja nieusuniętego materiału w języku osoby.</summary>
    Task<bool> IsUsedByLiveContentAsync(Person person, CancellationToken ct);
}
