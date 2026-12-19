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

internal sealed class ListContentsHandler(MaterialsDbContext db, TimeProvider clock) : IRequestHandler<ListContentsQuery, Result<Page<ContentListItem>>>
{
    public async Task<Result<Page<ContentListItem>>> Handle(ListContentsQuery query, CancellationToken cancellationToken)
    {
        if (!QueryParameter.OptionalEnum<VersionState>(query.State, "state").TryGetValue(out var state, out var invalidState)) return invalidState;
        if (!QueryParameter.Optional(query.Language, "language", LanguageCode.Create).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (!QueryParameter.OptionalEnum<ContentType>(query.Type, "type").TryGetValue(out var type, out var invalidType)) return invalidType;
        if (!QueryParameter.Optional(query.Experience, "experience", ExperienceCode.Create).TryGetValue(out var experience, out var invalidExperience)) return invalidExperience;
        if (!QueryParameter.OptionalText(query.Q, "q").TryGetValue(out var q, out var invalidQ)) return invalidQ;
        if (!PageRequest<UpdatedKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;

        var contents = db.Contents.AsNoTracking();
        if (type is not null) contents = contents.Where(c => c.Type == type);
        // One version has to meet all the conditions, so a published material of another experience is not found.
        if (state is not null || language is not null || experience is not null || query.Stale is true || query.ReviewOverdue is true)
        {
            var matching = db.ContentVersions.Where(v => (state == null || v.State == state) && (language == null || v.Language == language)
                && (experience == null || v.Experiences.Any(e => e.Code == experience)));
            if (query.Stale is true) matching = matching.WhereStale(db);
            if (query.ReviewOverdue is true) matching = matching.WhereReviewOverdue(clock);
            contents = contents.Where(c => matching.Any(v => v.ContentId == c.Id));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            contents = contents.Where(c => db.ContentVersions.Any(v => v.ContentId == c.Id && v.Title.Contains(q)));
        }

        if (page.After is { } after)
        {
            var lastUpdatedAt = after.UpdatedAt;
            var lastId = ContentId.From(after.Id);
            contents = contents.Where(c => c.UpdatedAt < lastUpdatedAt || (c.UpdatedAt == lastUpdatedAt && c.Id.CompareTo(lastId) > 0));
        }

        var rows = await contents.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id).Take(page.Limit + 1)
            .Select(c => new { c.Id, c.Type, c.CreatedAt, c.UpdatedAt })
            .ToListAsync(cancellationToken);
        var shown = rows.Take(page.Limit).ToList();
        var ids = shown.Select(c => c.Id).ToList();
        var versions = (await db.ContentVersions.AsNoTracking()
                .Where(v => ids.Contains(v.ContentId))
                .Select(v => new { v.ContentId, v.Id, v.Language, v.VersionNo, v.State, v.Title, v.ReviewDueAt, v.IsMajorChange, v.SourceVersionId, Experiences = v.Experiences.Select(e => e.Code).ToList() })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.ContentId);
        var facts = versions.ToDictionary(g => g.Key,
            g => g.Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State, v.IsMajorChange)).ToList());
        return new Page<ContentListItem>(
            [.. shown.Select(c => new ContentListItem(
                c.Id.Value, EnumText.ToText(c.Type), c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                    .Select(v => new ContentListVersion(v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title,
                        [.. v.Experiences.Select(e => e.Value).Order(StringComparer.Ordinal)], v.ReviewDueAt,
                        StaleCheck.IsStale(v.SourceVersionId?.Value, facts[v.ContentId])))]))],
            page.NextCursor(rows, c => new UpdatedKey(c.UpdatedAt, c.Id.Value)));
    }
}
