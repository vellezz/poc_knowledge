using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetContentBatch;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Wiele materiałów naraz, w kolejności żądania (najpierw identyfikatory, potem slugi), bez powtórzeń; nieznane
/// i niewidoczne są pomijane. Najwyżej <see cref="MaxBatchSize"/> pozycji łącznie.
/// </summary>
internal sealed class GetContentBatchHandler(MaterialsReadDbContext db, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<GetContentBatch, Result<IReadOnlyList<ContentSummary>>>
{
    public const int MaxBatchSize = 100;

    public async Task<Result<IReadOnlyList<ContentSummary>>> Handle(GetContentBatch query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        IReadOnlyList<Guid> ids = query.Ids ?? [];
        IReadOnlyList<string> slugs = query.Slugs ?? [];
        if (ids.Count + slugs.Count > MaxBatchSize)
            return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Można pobrać najwyżej {MaxBatchSize} materiałów naraz (ids i slugs łącznie).");
        if (ids.Count + slugs.Count == 0) return Result<IReadOnlyList<ContentSummary>>.Success([]);

        var wantedIds = ids.Distinct().ToList();
        var wantedSlugs = slugs.Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var rows = await db.VisibleContentVersions(reader)
            .Join(db.Contents.Where(c => wantedIds.Contains(c.Id) || wantedSlugs.Contains(c.Slug)), v => v.ContentId, c => c.Id, SummaryProjection.Projection)
            .ToListAsync(cancellationToken);
        var found = await summaries.SummariesAsync(rows, reader.Language, cancellationToken);

        var byId = found.ToDictionary(s => s.Id);
        var bySlug = found.ToDictionary(s => s.Slug, StringComparer.OrdinalIgnoreCase);
        var ordered = new List<ContentSummary>();
        var added = new HashSet<Guid>();
        foreach (var summary in ids.Select(id => byId.GetValueOrDefault(id)).Concat(slugs.Select(s => s is null ? null : bySlug.GetValueOrDefault(s))))
        {
            if (summary is not null && added.Add(summary.Id)) ordered.Add(summary);
        }

        return ordered;
    }
}
