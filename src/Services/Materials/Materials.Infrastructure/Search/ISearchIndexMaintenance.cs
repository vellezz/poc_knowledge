using Materials.Domain.Codes;

namespace Materials.Infrastructure.Search;

public interface ISearchIndexMaintenance
{
    Task EnsureIndexAsync(LanguageCode language, CancellationToken ct);

    Task IndexBatchAsync(LanguageCode language, IReadOnlyList<SearchDocument> documents, CancellationToken ct);

    Task RemoveBatchAsync(LanguageCode language, IReadOnlyCollection<Guid> contentIds, CancellationToken ct);

    Task<IReadOnlyList<Guid>> ListDocumentIdsAsync(LanguageCode language, CancellationToken ct);
}
