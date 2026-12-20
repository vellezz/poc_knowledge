using Materials.Infrastructure.Search.Editorial;
using Materials.Application.Features;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Application.BuildingBlocks.Security;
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

internal sealed class ListContentsHandler(MaterialsDbContext db, TimeProvider clock, ICurrentUser user, EditorialSearch search) : IRequestHandler<ListContentsQuery, Result<Page<ContentListItem>>>
{
    public async Task<Result<Page<ContentListItem>>> Handle(ListContentsQuery query, CancellationToken cancellationToken)
    {
        if (!QueryParameter.OptionalEnum<VersionState>(query.State, "state").TryGetValue(out var state, out var invalidState)) return invalidState;
        if (!QueryParameter.OptionalEnum<ListSort>(query.Sort, "sort").TryGetValue(out var chosen, out var invalidSort)) return invalidSort;
        if (!ContentCriteria.Create(query.Language, query.Type, query.Experience, query.Tag, query.Stale, query.ReviewOverdue, query.Q).TryGetValue(out var criteria, out var invalid)) return invalid;
        if (query.Mine is true) criteria = criteria with { Editor = user.Subject };
        criteria = criteria with { Text = await search.MatchAsync(SubjectKind.Content, criteria.Q, cancellationToken) };
        if (query.Deleted is true) criteria = criteria with { Deleted = true };
        if (!PageRequest<SortKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var sort = chosen ?? ListSort.Updated;
        if (page.After is not null && page.After.Sort != sort) return PagingErrors.InvalidCursor;

        var polish = LanguageCode.FromStored("pl");
        // The title is the one the list shows: of the newest Polish version, or of the first other language.
        var keyed = criteria.Matching(db, clock, state, query.Todo).Select(c => new Row
        {
            Id = c.Id,
            Type = c.Type,
            CreatedAt = c.CreatedAt,
            UpdatedAt = c.UpdatedAt,
            Title = EF.Functions.Collate(
                db.ContentVersions.Where(v => v.ContentId == c.Id)
                    .OrderBy(v => v.Language == polish ? 0 : 1).ThenBy(v => v.Language).ThenByDescending(v => v.VersionNo)
                    .Select(v => v.Title).FirstOrDefault() ?? "",
                SortCollation.Name),
            Review = db.ContentVersions.Where(v => v.ContentId == c.Id && v.State == VersionState.Published).Min(v => v.ReviewDueAt) ?? DateOnly.MaxValue,
        });

        if (page.After is { } after)
        {
            var last = ContentId.From(after.Id);
            keyed = sort switch
            {
                ListSort.UpdatedAsc => keyed.Where(c => c.UpdatedAt > after.UpdatedAt || (c.UpdatedAt == after.UpdatedAt && c.Id.CompareTo(last) > 0)),
                ListSort.Title => keyed.Where(c => string.Compare(c.Title, after.Title) > 0 || (c.Title == after.Title && c.Id.CompareTo(last) > 0)),
                ListSort.TitleDesc => keyed.Where(c => string.Compare(c.Title, after.Title) < 0 || (c.Title == after.Title && c.Id.CompareTo(last) > 0)),
                ListSort.Review => keyed.Where(c => c.Review > after.Review || (c.Review == after.Review && c.Id.CompareTo(last) > 0)),
                _ => keyed.Where(c => c.UpdatedAt < after.UpdatedAt || (c.UpdatedAt == after.UpdatedAt && c.Id.CompareTo(last) > 0)),
            };
        }

        var ordered = sort switch
        {
            ListSort.UpdatedAsc => keyed.OrderBy(c => c.UpdatedAt),
            ListSort.Title => keyed.OrderBy(c => c.Title),
            ListSort.TitleDesc => keyed.OrderByDescending(c => c.Title),
            ListSort.Review => keyed.OrderBy(c => c.Review),
            _ => keyed.OrderByDescending(c => c.UpdatedAt),
        };
        var rows = await ordered.ThenBy(c => c.Id).Take(page.Limit + 1).ToListAsync(cancellationToken);
        var shown = rows.Take(page.Limit).ToList();
        var ids = shown.Select(c => c.Id).ToList();
        // The versions of a deleted material are hidden with it, except in the bin.
        var known = criteria.Deleted ? db.ContentVersions.IgnoreQueryFilters() : db.ContentVersions;
        var versions = (await known.AsNoTracking()
                .Where(v => ids.Contains(v.ContentId))
                .Select(v => new { v.ContentId, v.Id, v.Language, v.VersionNo, v.State, v.Title, v.Summary, v.ReviewDueAt, v.PublishAt, v.SourceVersionId, Last = v.WorkflowLog.OrderByDescending(l => l.At).Select(l => new { l.UserId, l.At }).FirstOrDefault(), Experiences = v.Experiences.Select(e => e.Code).ToList(), Tags = v.Tags.Select(t => t.Code).ToList() })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.ContentId);
        var facts = versions.ToDictionary(g => g.Key,
            g => g.Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State)).ToList());
        return new Page<ContentListItem>(
            [.. shown.Select(c => new ContentListItem(
                c.Id.Value, EnumText.ToText(c.Type), c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                    .Select(v => new ContentListVersion(v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title, v.Summary,
                        [.. v.Experiences.Select(e => e.Value).Order(StringComparer.Ordinal)], [.. v.Tags.Select(t => t.Value).Order(StringComparer.Ordinal)], v.ReviewDueAt,
                        StaleCheck.IsStale(v.SourceVersionId?.Value, facts[v.ContentId]), v.PublishAt))],
                // The one who took the newest step of any version: started a draft, asked for a review, published.
                versions[c.Id].Where(v => v.Last is not null).OrderByDescending(v => v.Last!.At).Select(v => v.Last!.UserId).FirstOrDefault()))],
            page.NextCursor(rows, c => new SortKey(sort, c.UpdatedAt, c.Title, c.Review, c.Id.Value)));
    }

    private sealed class Row
    {
        public required ContentId Id { get; init; }
        public required ContentType Type { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
        public required DateTimeOffset UpdatedAt { get; init; }
        public required string Title { get; init; }
        public required DateOnly Review { get; init; }
    }
}
