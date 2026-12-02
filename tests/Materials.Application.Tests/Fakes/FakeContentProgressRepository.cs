using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeContentProgressRepository : IContentProgressRepository
{
    public PendingList<ContentProgress> Store { get; } = new();

    public List<ContentProgress> Items => Store.Items;

    public Task<ContentProgress?> FindAsync(UserId userId, Guid contentId, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(p => p.UserId == userId && p.ContentId == contentId));

    public ContentProgress Add(ContentProgress progress)
    {
        Store.Add(progress);
        return progress;
    }

    public Task<IReadOnlyList<CompletedContent>> CompletedAmongAsync(UserId userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<CompletedContent>>([.. Items
            .Where(p => p.UserId == userId && contentIds.Contains(p.ContentId) && p.CompletedAt is not null)
            .Select(p => new CompletedContent(p.ContentId, p.CompletedAt!.Value))]);

    public Task<IReadOnlyList<ContentProgress>> UnfinishedOfUserAsync(UserId userId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<ContentProgress>>([.. Items.Where(p => p.UserId == userId && p.Status != UserContentStatus.Completed)]);
}
