using Materials.Infrastructure.Search.Editorial;
using Materials.Application.Features;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Common;
using Materials.Application.Features.Courses.ListCourses;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Courses.ListCourses;

internal sealed class ListCoursesHandler(MaterialsDbContext db, TimeProvider clock, ICurrentUser user, EditorialSearch search) : IRequestHandler<ListCoursesQuery, Result<Page<CourseListItem>>>
{
    public async Task<Result<Page<CourseListItem>>> Handle(ListCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!QueryParameter.OptionalEnum<VersionState>(query.State, "state").TryGetValue(out var state, out var invalidState)) return invalidState;
        if (!QueryParameter.OptionalEnum<ListSort>(query.Sort, "sort").TryGetValue(out var chosen, out var invalidSort)) return invalidSort;
        if (!CourseCriteria.Create(query.Language, query.Experience, query.Q).TryGetValue(out var criteria, out var invalid)) return invalid;
        if (query.Mine is true) criteria = criteria with { Editor = user.Subject };
        criteria = criteria with { Text = await search.MatchAsync(SubjectKind.Course, criteria.Q, cancellationToken) };
        if (query.Deleted is true) criteria = criteria with { Deleted = true };
        if (!PageRequest<SortKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var sort = chosen ?? ListSort.Updated;
        if (page.After is not null && page.After.Sort != sort) return PagingErrors.InvalidCursor;

        var polish = LanguageCode.FromStored("pl");
        // The title is the one the list shows: of the newest Polish version, or of the first other language.
        var keyed = criteria.Matching(db, clock, state, query.Todo).Select(c => new Row
        {
            Id = c.Id,
            CreatedAt = c.CreatedAt,
            UpdatedAt = c.UpdatedAt,
            Title = EF.Functions.Collate(
                db.CourseVersions.Where(v => v.CourseId == c.Id)
                    .OrderBy(v => v.Language == polish ? 0 : 1).ThenBy(v => v.Language).ThenByDescending(v => v.VersionNo)
                    .Select(v => v.Title).FirstOrDefault() ?? "",
                SortCollation.Name),
            Review = db.CourseVersions.Where(v => v.CourseId == c.Id && v.State == VersionState.Published).Min(v => v.ReviewDueAt) ?? DateOnly.MaxValue,
        });

        if (page.After is { } after)
        {
            var last = CourseId.From(after.Id);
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
        // The versions of a deleted course are hidden with it, except in the bin.
        var known = criteria.Deleted ? db.CourseVersions.IgnoreQueryFilters() : db.CourseVersions;
        var versions = (await known.AsNoTracking()
                .Where(v => ids.Contains(v.CourseId))
                .Select(v => new { v.CourseId, v.Id, v.Language, v.VersionNo, v.State, v.Title, v.ReviewDueAt, v.PublishAt, v.SourceVersionId, Last = v.WorkflowLog.OrderByDescending(l => l.At).Select(l => new { l.UserId, l.At }).FirstOrDefault(), Experiences = v.Experiences.Select(e => e.Code).ToList() })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.CourseId);
        var facts = versions.ToDictionary(g => g.Key,
            g => g.Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State)).ToList());
        return new Page<CourseListItem>(
            [.. shown.Select(c => new CourseListItem(
                c.Id.Value, c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                    .Select(v => new CourseListVersion(v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title,
                        [.. v.Experiences.Select(e => e.Value).Order(StringComparer.Ordinal)], v.ReviewDueAt,
                        StaleCheck.IsStale(v.SourceVersionId?.Value, facts[v.CourseId]), v.PublishAt))],
                versions[c.Id].Where(v => v.Last is not null).OrderByDescending(v => v.Last!.At).Select(v => v.Last!.UserId).FirstOrDefault()))],
            page.NextCursor(rows, c => new SortKey(sort, c.UpdatedAt, c.Title, c.Review, c.Id.Value)));
    }

    private sealed class Row
    {
        public required CourseId Id { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
        public required DateTimeOffset UpdatedAt { get; init; }
        public required string Title { get; init; }
        public required DateOnly Review { get; init; }
    }
}
