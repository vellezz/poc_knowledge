using Materials.Domain.Common;

namespace Materials.Domain.Contents;

public interface IContentRepository
{
    Task<Content?> GetAsync(ContentId id, CancellationToken ct);

    Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct);

    Task<ContentUsage> FindUsageAsync(ContentId id, CancellationToken ct);

    void Add(Content content);
}
