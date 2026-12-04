using Materials.Application.Common;
using Materials.Application.Features.Contents.ListContents;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Contents.ListContents;

internal sealed class ListContentsHandler(MaterialsDbContext db) : IRequestHandler<ListContentsQuery, Result<Page<ContentListItem>>>
{
    public async Task<Result<Page<ContentListItem>>> Handle(ListContentsQuery query, CancellationToken cancellationToken)
    {
        if (!QueryParameter.OptionalEnum<VersionState>(query.State, "state").TryGetValue(out var state, out var invalidState)) return invalidState;
        if (!QueryParameter.Optional(query.Language, "language", LanguageCode.Create).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (!QueryParameter.OptionalText(query.Q, "q").TryGetValue(out var q, out var invalidQ)) return invalidQ;
        if (!PageRequest<UpdatedKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;

        var contents = db.Contents.AsNoTracking();
        if (state is not null || language is not null)
        {
            contents = contents.Where(c => db.ContentVersions.Any(v => v.ContentId == c.Id
                && (state == null || v.State == state) && (language == null || v.Language == language)));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            contents = contents.Where(c => ((string)c.Slug).Contains(q) || db.ContentVersions.Any(v => v.ContentId == c.Id && v.Title.Contains(q)));
        }

        if (page.After is { } after)
        {
            var lastUpdatedAt = after.UpdatedAt;
            var lastId = ContentId.From(after.Id);
            contents = contents.Where(c => c.UpdatedAt < lastUpdatedAt || (c.UpdatedAt == lastUpdatedAt && c.Id.CompareTo(lastId) > 0));
        }

        var rows = await contents.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id).Take(page.Limit + 1)
            .Select(c => new { c.Id, c.Slug, c.Type, c.CreatedAt, c.UpdatedAt })
            .ToListAsync(cancellationToken);
        var shown = rows.Take(page.Limit).ToList();
        var ids = shown.Select(c => c.Id).ToList();
        var versions = (await db.ContentVersions.AsNoTracking()
                .Where(v => ids.Contains(v.ContentId))
                .Select(v => new { v.ContentId, v.Id, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.ContentId);
        return new Page<ContentListItem>(
            [.. shown.Select(c => new ContentListItem(
                c.Id.Value, c.Slug.Value, EnumText.ToText(c.Type), c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                    .Select(v => new ContentListVersion(v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title))]))],
            page.NextCursor(rows, c => new UpdatedKey(c.UpdatedAt, c.Id.Value)));
    }
}
