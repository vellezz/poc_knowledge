using Materials.Domain.Tags;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeTagRepository : ITagRepository
{
    public List<Tag> Items { get; } = [];

    public HashSet<Tag> UsedByLiveContent { get; } = [];

    public Task<Tag?> FindAsync(string code, string language, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(t => t.Code.Value == code && t.Language.Value == language));

    public void Add(Tag tag) => Items.Add(tag);

    public void Remove(Tag tag) => Items.Remove(tag);

    public Task<bool> IsUsedByLiveContentAsync(Tag tag, CancellationToken ct) => Task.FromResult(UsedByLiveContent.Contains(tag));
}
