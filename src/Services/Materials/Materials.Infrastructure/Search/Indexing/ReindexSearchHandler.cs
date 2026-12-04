using Materials.Application.BuildingBlocks.RequestCodes;
using Materials.Application.Features.Search.ReindexSearch;
using Materials.Infrastructure.Search;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Infrastructure.Search.Indexing;

internal sealed class ReindexSearchHandler(ISearchIndexMaintenance maintenance, SearchSourceService source)
    : IRequestHandler<ReindexSearchCommand, Result<ReindexResult>>
{
    public const int ReindexBatchSize = 100;

    public async Task<Result<ReindexResult>> Handle(ReindexSearchCommand request, CancellationToken ct)
    {
        if (!LanguageCode.Create(request.Language, "language").TryGetValue(out var language, out var invalidLanguage)) return RequestCodeErrors.InvalidLanguage(invalidLanguage);
        if (!await source.LanguageExistsAsync(language, ct)) return RequestCodeErrors.UnknownLanguage(language);
        await maintenance.EnsureIndexAsync(language, ct);

        var indexedVersions = new Dictionary<Guid, Guid>();
        var published = await source.ListPublishedVersionsAsync(language, ct);
        await UpsertAsync(language, [.. published.Keys.Order()], indexedVersions, ct);
        var indexed = indexedVersions.Count;

        var inEngine = await maintenance.ListDocumentIdsAsync(language, ct);
        await maintenance.RemoveBatchAsync(language, [.. inEngine.Where(id => !indexedVersions.ContainsKey(id))], ct);

        var now = await source.ListPublishedVersionsAsync(language, ct);
        var changed = now.Where(p => !indexedVersions.TryGetValue(p.Key, out var version) || version != p.Value).Select(p => p.Key).ToList();
        var gone = indexedVersions.Keys.Where(id => !now.ContainsKey(id)).ToList();
        await UpsertAsync(language, changed, indexedVersions, ct);
        await maintenance.RemoveBatchAsync(language, gone, ct);

        return new ReindexResult(indexed);
    }

    private async Task UpsertAsync(LanguageCode language, IReadOnlyList<Guid> contentIds, Dictionary<Guid, Guid> indexedVersions, CancellationToken ct)
    {
        foreach (var batch in contentIds.Chunk(ReindexBatchSize))
        {
            var contents = await source.GetPublishedAsync(batch, language, ct);
            await maintenance.IndexBatchAsync(language, [.. contents.Select(SearchDocuments.From)], ct);
            foreach (var content in contents)
            {
                indexedVersions[content.ContentId] = content.VersionId;
            }

            await maintenance.RemoveBatchAsync(language, [.. batch.Except(contents.Select(c => c.ContentId))], ct);
        }
    }
}
