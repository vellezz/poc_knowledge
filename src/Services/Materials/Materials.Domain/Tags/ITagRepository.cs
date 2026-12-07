using Materials.Domain.Codes;

namespace Materials.Domain.Tags;

public interface ITagRepository
{
    Task<Tag?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct);

    void Add(Tag tag);

    void Remove(Tag tag);

    Task<bool> IsUsedByLiveVersionAsync(Tag tag, CancellationToken ct);
}
