using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress;

public interface IContentProgressRepository
{
    Task<ContentProgress?> FindAsync(UserId userId, Guid contentId, CancellationToken ct);

    ContentProgress Add(ContentProgress progress);

    Task<IReadOnlyList<ContentProgress>> UnfinishedOfUserAsync(UserId userId, CancellationToken ct);

    Task<IReadOnlyList<CompletedContent>> CompletedAmongAsync(UserId userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct);
}
