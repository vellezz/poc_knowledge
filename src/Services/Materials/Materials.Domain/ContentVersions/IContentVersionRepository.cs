using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

public interface IContentVersionRepository
{
    Task<ContentVersion?> GetAsync(ContentVersionId id, CancellationToken ct);

    Task<ContentVersion?> GetForRevisionAsync(ContentVersionId id, byte[] expectedRowVersion, CancellationToken ct);

    Task<ContentVersion?> FindPublishedAsync(ContentId contentId, LanguageCode language, CancellationToken ct);

    Task<IReadOnlyList<ContentVersion>> ListPublishedAsync(ContentId contentId, CancellationToken ct);

    Task<VersionLine> GetLineAsync(ContentId contentId, LanguageCode language, CancellationToken ct);

    Task<IReadOnlySet<Guid>> PublishedInAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct);

    Task<bool> IsStaleAsync(ContentVersion version, CancellationToken ct);

    void Add(ContentVersion version);
}
