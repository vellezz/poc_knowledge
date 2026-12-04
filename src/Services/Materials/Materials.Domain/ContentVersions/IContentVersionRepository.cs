using Materials.Domain.Codes;
using Materials.Domain.Contents;
using Materials.Domain.Workflow;

namespace Materials.Domain.ContentVersions;

public interface IContentVersionRepository : IEditorialVersionRepository<ContentVersion, ContentVersionId, ContentId>
{
    Task<IReadOnlySet<ContentId>> PublishedInAsync(IReadOnlyCollection<ContentId> contentIds, LanguageCode language, CancellationToken ct);
}
