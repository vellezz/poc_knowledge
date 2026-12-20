using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeContentRepository : IContentRepository
{
    public List<Content> Items { get; } = [];

    public ContentUsage Usage { get; set; } = new([], []);

    public Task<Content?> GetAsync(ContentId id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(c => c.Id == id && !c.IsDeleted));

    public Task<Content?> GetDeletedAsync(ContentId id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(c => c.Id == id && c.IsDeleted));

    public Task<ContentUsage> FindUsageAsync(ContentId id, CancellationToken ct) => Task.FromResult(Usage);

    public void Add(Content content) => Items.Add(content);
}
