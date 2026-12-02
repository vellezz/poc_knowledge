using Materials.Domain.Codes;

namespace Materials.Domain.Tags;

/// <summary>Tagi: wpis na kod i język.</summary>
public interface ITagRepository
{
    /// <summary>Tag do zmiany (śledzony przez jednostkę pracy) albo <c>null</c>.</summary>
    Task<Tag?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct);

    void Add(Tag tag);

    void Remove(Tag tag);

    /// <summary>Czy tag ma wersja nieusuniętego materiału w języku tagu.</summary>
    Task<bool> IsUsedByLiveContentAsync(Tag tag, CancellationToken ct);
}
