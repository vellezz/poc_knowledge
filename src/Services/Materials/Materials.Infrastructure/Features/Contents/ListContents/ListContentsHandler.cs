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
        if (!QueryParameter.Optional(query.Tag, "tag", DictionaryCode.Create).TryGetValue(out var tag, out var invalidTag)) return invalidTag;
        if (!QueryParameter.OptionalText(query.Q, "q").TryGetValue(out var q, out var invalidQ)) return invalidQ;
        if (!PageRequest<UpdatedKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;

        var contents = db.Contents.AsNoTracking();
        if (type is not null) contents = contents.Where(c => c.Type == type);
        // One version has to meet all the conditions, so a published material of another experience is not found.
        if (state is not null || language is not null || experience is not null || tag is not null || query.Stale is true || query.ReviewOverdue is true)
        {
            var matching = db.ContentVersions.Where(v => (state == null || v.State == state) && (language == null || v.Language == language)
                && (experience == null || v.Experiences.Any(e => e.Code == experience))
                && (tag == null || v.Tags.Any(t => t.Code == tag)));
            if (query.Stale is true) matching = matching.WhereStale(db);
            if (query.ReviewOverdue is true) matching = matching.WhereReviewOverdue(clock);
            contents = contents.Where(c => matching.Any(v => v.ContentId == c.Id));
        }

        if (query.Todo is { } todo)
        {
            var waiting = db.ContentVersions.WhereWaiting(db, clock);
            // A material without any version still waits for its first text.
            contents = contents.Where(c => (waiting.Any(v => v.ContentId == c.Id) || !db.ContentVersions.Any(v => v.ContentId == c.Id)) == todo);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            contents = contents.Where(c => db.ContentVersions.Any(v => v.ContentId == c.Id
                && (EF.Functions.Collate(v.Title, SearchCollation.Name).Contains(q)
                    || EF.Functions.Collate(v.Summary!, SearchCollation.Name).Contains(q)
                    || EF.Functions.Collate(v.Body.Markdown, SearchCollation.Name).Contains(q)
                    || db.Tags.Any(t => t.Language == v.Language && v.Tags.Any(own => own.Code == t.Code) && EF.Functions.Collate(t.Name, SearchCollation.Name).Contains(q)))));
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
                .Select(v => new { v.ContentId, v.Id, v.Language, v.VersionNo, v.State, v.Title, v.Summary, v.ReviewDueAt, v.IsMajorChange, v.SourceVersionId, Last = v.WorkflowLog.OrderByDescending(l => l.At).Select(l => new { l.UserId, l.At }).FirstOrDefault(), Experiences = v.Experiences.Select(e => e.Code).ToList(), Tags = v.Tags.Select(t => t.Code).ToList() })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.ContentId);
        var facts = versions.ToDictionary(g => g.Key,
            g => g.Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State, v.IsMajorChange)).ToList());
        return new Page<ContentListItem>(
            [.. shown.Select(c => new ContentListItem(
                c.Id.Value, EnumText.ToText(c.Type), c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                    .Select(v => new ContentListVersion(v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title, v.Summary,
                        [.. v.Experiences.Select(e => e.Value).Order(StringComparer.Ordinal)], [.. v.Tags.Select(t => t.Value).Order(StringComparer.Ordinal)], v.ReviewDueAt,
                        StaleCheck.IsStale(v.SourceVersionId?.Value, facts[v.ContentId])))],
                // The one who took the newest step of any version: started a draft, asked for a review, published.
                versions[c.Id].Where(v => v.Last is not null).OrderByDescending(v => v.Last!.At).Select(v => v.Last!.UserId).FirstOrDefault()))],
            page.NextCursor(rows, c => new UpdatedKey(c.UpdatedAt, c.Id.Value)));
    }
}
