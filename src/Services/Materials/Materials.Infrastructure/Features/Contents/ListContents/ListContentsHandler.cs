using Materials.Application.Features.Contents.ListContents;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ListContentsQuery = Materials.Application.Features.Contents.ListContents.ListContents;

namespace Materials.Infrastructure.Features.Contents.ListContents;

internal sealed class ListContentsHandler(MaterialsDbContext db) : IRequestHandler<ListContentsQuery, Result<Page<ContentListItem>>>
{
    public async Task<Result<Page<ContentListItem>>> Handle(ListContentsQuery query, CancellationToken cancellationToken)
    {
        if (!AdminListing.Parse(query.State, query.Language, query.Q, query.Cursor, query.Limit).TryGetValue(out var filter, out var invalidFilter)) return invalidFilter;

        var contents = db.Contents.AsNoTracking().Where(c => !c.IsDeleted);
        if (filter.State is not null || filter.Language is not null)
        {
            contents = contents.Where(c => db.ContentVersions.Any(v => v.ContentId == c.Id
                && (filter.State == null || v.State == filter.State) && (filter.Language == null || v.Language == LanguageFilter.Parse(filter.Language))));
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            contents = contents.Where(c => ((string)(object)c.Slug).Contains(filter.Q) || db.ContentVersions.Any(v => v.ContentId == c.Id && v.Title.Contains(filter.Q)));
        }

        if (filter.LastUpdatedAt is { } lastUpdatedAt)
        {
            contents = contents.Where(c => c.UpdatedAt < lastUpdatedAt || (c.UpdatedAt == lastUpdatedAt && ((Guid)(object)c.Id).CompareTo(filter.LastId) > 0));
        }

        var rows = await contents.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id).Take(filter.Take + 1)
            .Select(c => new { c.Id, c.Slug, c.Type, c.CreatedAt, c.UpdatedAt })
            .ToListAsync(cancellationToken);
        var page = rows.Take(filter.Take).ToList();
        var ids = page.Select(c => c.Id).ToList();
        var versions = (await db.ContentVersions.AsNoTracking()
                .Where(v => ids.Contains(v.ContentId))
                .Select(v => new { v.ContentId, v.Id, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.ContentId);
        return new Page<ContentListItem>(
            [.. page.Select(c => new ContentListItem(
                c.Id.Value, c.Slug.Value, EnumText.ToText(c.Type), c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                    .Select(v => new ContentListVersion(v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title))]))],
            rows.Count > filter.Take ? AdminListing.CursorAfter(page[^1].UpdatedAt, page[^1].Id.Value) : null);
    }
}
