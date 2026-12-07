using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetContentBatch;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading.GetContentBatch;

internal sealed class GetContentBatchHandler(MaterialsDbContext db, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<GetContentBatchQuery, Result<IReadOnlyList<ContentSummary>>>
{
    public async Task<Result<IReadOnlyList<ContentSummary>>> Handle(GetContentBatchQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        IReadOnlyList<Guid> ids = query.Ids ?? [];
        if (ids.Count > ContentBatchErrors.MaxBatchSize) return ContentBatchErrors.TooLarge;
        if (ids.Count == 0) return Result<IReadOnlyList<ContentSummary>>.Success([]);

        var wantedIds = ids.Distinct().Select(ContentId.From).ToList();
        var rows = await db.VisibleContentVersions(reader)
            .Join(db.Contents.Where(c => wantedIds.Contains(c.Id)), v => v.ContentId, c => c.Id, SummaryProjection.Projection)
            .ToListAsync(cancellationToken);
        var found = (await summaries.SummariesAsync(rows, reader.Language, cancellationToken)).ToDictionary(s => s.Id);
        return ids.Distinct().Select(id => found.GetValueOrDefault(id)).OfType<ContentSummary>().ToList();
    }
}
