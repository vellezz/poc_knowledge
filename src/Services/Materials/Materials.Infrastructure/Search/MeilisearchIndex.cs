using Materials.Domain.Codes;
using Materials.Infrastructure.Search.Engine;

namespace Materials.Infrastructure.Search;

internal sealed class MeilisearchIndex(IndexSearch search, IndexWrites writes) : ISearchIndex, ISearchIndexMaintenance
{
    public const string HttpClientName = "meilisearch";

    public Task<SearchResult> SearchAsync(SearchCriteria query, CancellationToken ct) => search.SearchAsync(query, ct);

    public Task IndexAsync(SearchDocument document, CancellationToken ct) => writes.AddAsync(document.Language, [document], ct);

    public Task RemoveAsync(Guid contentId, LanguageCode language, CancellationToken ct) => writes.RemoveAsync(language, [contentId], ct);

    public Task EnsureIndexAsync(LanguageCode language, CancellationToken ct) => writes.EnsureIndexAsync(language, ct);

    public Task IndexBatchAsync(LanguageCode language, IReadOnlyList<SearchDocument> documents, CancellationToken ct)
        => writes.AddAsync(language, documents, ct);

    public Task RemoveBatchAsync(LanguageCode language, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
        => writes.RemoveAsync(language, contentIds, ct);

    public Task<IReadOnlyList<Guid>> ListDocumentIdsAsync(LanguageCode language, CancellationToken ct) => writes.ListIdsAsync(language, ct);
}
