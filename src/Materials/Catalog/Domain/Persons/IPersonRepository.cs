namespace Materials.Catalog.Domain.Persons;

/// <summary>Osoby. Klucz (kod, język) jest porównywany tak, jak porównuje go baza, także gdy pochodzi wprost z adresu żądania.</summary>
public interface IPersonRepository
{
    /// <summary>Osoba do zmiany (śledzona przez jednostkę pracy) albo <c>null</c>.</summary>
    Task<Person?> FindAsync(string code, string language, CancellationToken ct);

    void Add(Person person);

    void Remove(Person person);

    /// <summary>Czy osobę ma wersja nieusuniętego materiału w języku osoby.</summary>
    Task<bool> IsUsedByLiveContentAsync(Person person, CancellationToken ct);
}
