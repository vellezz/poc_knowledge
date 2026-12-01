namespace Materials.Catalog.Domain.Tags;

/// <summary>
/// Tagi. Klucz (<paramref name="code"/>, <paramref name="language"/>) jest porównywany tak, jak porównuje go baza, także
/// gdy pochodzi wprost z adresu żądania.
/// </summary>
public interface ITagRepository
{
    /// <summary>Tag do zmiany (śledzony przez jednostkę pracy) albo <c>null</c>.</summary>
    Task<Tag?> FindAsync(string code, string language, CancellationToken ct);

    void Add(Tag tag);

    void Remove(Tag tag);

    /// <summary>Czy tag ma wersja nieusuniętego materiału w języku tagu.</summary>
    Task<bool> IsUsedByLiveContentAsync(Tag tag, CancellationToken ct);
}
