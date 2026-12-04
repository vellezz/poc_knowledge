using Materials.Domain.Codes;

namespace Materials.Domain.Terms;

public interface ITermRepository
{
    Task<Term?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct);

    Task<Term?> FindIncludingDeletedAsync(DictionaryCode code, LanguageCode language, CancellationToken ct);

    void Add(Term term);

    Task<bool> IsUsedByPublishedVersionAsync(Term term, CancellationToken ct);
}
