using Materials.Domain.Codes;
using Materials.Domain.Terms;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeTermRepository : ITermRepository
{
    public List<Term> Items { get; } = [];

    public HashSet<Term> UsedByPublishedVersion { get; } = [];

    public Task<Term?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(t => t.Code == code && t.Language == language && !t.IsDeleted));

    public Task<Term?> FindIncludingDeletedAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(t => t.Code == code && t.Language == language));

    public void Add(Term term) => Items.Add(term);

    public Task<bool> IsUsedByPublishedVersionAsync(Term term, CancellationToken ct) => Task.FromResult(UsedByPublishedVersion.Contains(term));
}
