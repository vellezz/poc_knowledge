using Materials.Application.Features.Contents.ListContents;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Contents;

/// <summary>
/// Materiały w panelu od ostatnio zmienionych (<c>UpdatedAt</c> malejąco, remis po <c>Id</c>), stronicowane kursorem.
/// Filtry: stan i język (materiał ma wersję spełniającą oba), <c>q</c> w slugu albo w tytule którejkolwiek wersji.
/// </summary>
internal sealed class ListContentsHandler(MaterialsReadDbContext db) : IRequestHandler<ListContents, Result<Page<ContentListItem>>>
{
    public async Task<Result<Page<ContentListItem>>> Handle(ListContents query, CancellationToken cancellationToken)
    {
        if (!AdminListing.Parse(query.State, query.Language, query.Q, query.Cursor, query.Limit).TryGetValue(out var filter, out var invalidFilter)) return invalidFilter;
        var contents = db.Contents.AsNoTracking();
        if (filter.State is not null || filter.Language is not null)
        {
            contents = contents.Where(c => db.ContentVersions.Any(v => v.ContentId == c.Id
                && (filter.State == null || v.State == filter.State) && (filter.Language == null || v.Language == LanguageFilter.Parse(filter.Language))));
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            contents = contents.Where(c => c.Slug.Contains(filter.Q) || db.ContentVersions.Any(v => v.ContentId == c.Id && v.Title.Contains(filter.Q)));
        }

        var (page, next) = await AdminListing.PageAsync(AdminListing.Ordered(contents, filter), filter.Take, cancellationToken);
        var ids = page.Select(c => c.Id).ToList();
        var versions = (await db.ContentVersions.AsNoTracking()
                .Where(v => ids.Contains(v.ContentId))
                .Select(v => new { v.ContentId, v.Id, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.ContentId);
        return new Page<ContentListItem>(
            [.. page.Select(c => new ContentListItem(
                c.Id, c.Slug, EnumText.ToText(c.Type), c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo)
                    .Select(v => new ContentListVersion(v.Id, v.Language.Value, v.VersionNo, EnumText.ToText(v.State), v.Title))]))],
            next);
    }
}
