using Materials.Domain.Terms;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeTermRepository : ITermRepository
{
    public List<Term> Items { get; } = [];

    public HashSet<Term> UsedByPublishedVersion { get; } = [];

    public Task<Term?> FindAsync(string code, string language, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(t => t.Code.Value == code && t.Language.Value == language && !t.IsDeleted));

    public Task<Term?> FindIncludingDeletedAsync(string code, string language, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(t => t.Code.Value == code && t.Language.Value == language));

    public void Add(Term term) => Items.Add(term);

    public Task<bool> IsUsedByPublishedVersionAsync(Term term, CancellationToken ct) => Task.FromResult(UsedByPublishedVersion.Contains(term));
}
