using Materials.Application.Common;
using Materials.Application.Features.Contents;
using Materials.Application.Features.Contents.GetContent;
using Materials.Application.Features.Contents.ListContents;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Features.Versions;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Contents;

/// <summary>Materiały w panelu: odczyt z listą wersji, lista stronicowana kursorem.</summary>
public sealed class ContentQueries(MaterialsReadDbContext db)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    public const int MaxQueryLength = 200;

    public async Task<Result<ContentDetail>> GetAsync(Guid contentId, CancellationToken ct)
    {
        var content = await db.Contents.AsNoTracking().SingleOrDefaultAsync(c => c.Id == contentId, ct);
        if (content is null)
        {
            return Failure.NotFound($"Materiał {contentId} nie istnieje.");
        }

        var versions = await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == contentId)
            .OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
            .ToListAsync(ct);
        var facts = versions.Select(v => new VersionFacts(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange)).ToList();

        return new ContentDetail(
            content.Id, content.Slug, EnumText.ToText(content.Type), content.CreatedAt, content.UpdatedAt,
            [.. versions.Select(v => new ContentVersionSummary(
                v.Id, v.Language, v.VersionNo, EnumText.ToText(v.State), v.Title, v.IsMajorChange, v.PublishedAt, v.ReviewDueAt,
                v.SourceVersionId, StaleCheck.IsStale(v.SourceVersionId, facts)))]);
    }

    /// <summary>
    /// Lista od ostatnio zmienionych (<c>UpdatedAt</c> malejąco, remis po <c>Id</c>). Filtry: stan i język
    /// (materiał ma wersję spełniającą oba), <paramref name="q"/> w slugu albo w tytule którejkolwiek wersji.
    /// </summary>
    public async Task<Result<Page<ContentListItem>>> ListAsync(
        string? state, string? language, string? q, string? cursor, int? limit, CancellationToken ct)
    {
        var parsed = AdminListing.Parse(state, language, q, cursor, limit);
        if (!parsed.IsSuccess)
        {
            return parsed.Failure!;
        }

        var filter = parsed.Value;
        var query = db.Contents.AsNoTracking();
        if (filter.State is not null || filter.Language is not null)
        {
            query = query.Where(c => db.ContentVersions.Any(v => v.ContentId == c.Id
                && (filter.State == null || v.State == filter.State) && (filter.Language == null || v.Language == filter.Language)));
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            query = query.Where(c => c.Slug.Contains(filter.Q) || db.ContentVersions.Any(v => v.ContentId == c.Id && v.Title.Contains(filter.Q)));
        }

        var (page, next) = await AdminListing.PageAsync(AdminListing.Ordered(query, filter), filter.Take, ct);
        var ids = page.Select(c => c.Id).ToList();
        var versions = (await db.ContentVersions.AsNoTracking()
                .Where(v => ids.Contains(v.ContentId))
                .Select(v => new { v.ContentId, v.Id, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(ct))
            .ToLookup(v => v.ContentId);

        var items = page.Select(c => new ContentListItem(
            c.Id, c.Slug, EnumText.ToText(c.Type), c.CreatedAt, c.UpdatedAt,
            [.. versions[c.Id].OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
                .Select(v => new ContentListVersion(v.Id, v.Language, v.VersionNo, EnumText.ToText(v.State), v.Title))])).ToList();
        return new Page<ContentListItem>(items, next);
    }

}
