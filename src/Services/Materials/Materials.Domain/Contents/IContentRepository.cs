using Materials.Domain.Common;

namespace Materials.Domain.Contents;

public interface IContentRepository
{
    Task<Content?> GetAsync(ContentId id, CancellationToken ct);

    /// <summary>A material that was deleted and can still be restored.</summary>
    Task<Content?> GetDeletedAsync(ContentId id, CancellationToken ct);

    Task<ContentUsage> FindUsageAsync(ContentId id, CancellationToken ct);

    void Add(Content content);
}
