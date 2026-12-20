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

internal sealed class ListCoursesHandler(MaterialsDbContext db, TimeProvider clock) : IRequestHandler<ListCoursesQuery, Result<Page<CourseListItem>>>
{
    public async Task<Result<Page<CourseListItem>>> Handle(ListCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!QueryParameter.OptionalEnum<VersionState>(query.State, "state").TryGetValue(out var state, out var invalidState)) return invalidState;
        if (!QueryParameter.Optional(query.Language, "language", LanguageCode.Create).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (!QueryParameter.Optional(query.Experience, "experience", ExperienceCode.Create).TryGetValue(out var experience, out var invalidExperience)) return invalidExperience;
        if (!QueryParameter.OptionalText(query.Q, "q").TryGetValue(out var q, out var invalidQ)) return invalidQ;
        if (!PageRequest<UpdatedKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;

        var courses = db.Courses.AsNoTracking();
        if (state is not null || language is not null || experience is not null)
        {
            courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id
                && (state == null || v.State == state) && (language == null || v.Language == language)
                && (experience == null || v.Experiences.Any(e => e.Code == experience))));
        }

        if (query.Todo is { } todo)
        {
            var waiting = db.CourseVersions.WhereWaiting(db, clock);
            // A course without any version still waits for its first text.
            courses = courses.Where(c => (waiting.Any(v => v.CourseId == c.Id) || !db.CourseVersions.Any(v => v.CourseId == c.Id)) == todo);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id && EF.Functions.Collate(v.Title, SearchCollation.Name).Contains(q)));
        }

        if (page.After is { } after)
        {
            var lastUpdatedAt = after.UpdatedAt;
            var lastId = CourseId.From(after.Id);
            courses = courses.Where(c => c.UpdatedAt < lastUpdatedAt || (c.UpdatedAt == lastUpdatedAt && c.Id.CompareTo(lastId) > 0));
        }

        var rows = await courses.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id).Take(page.Limit + 1)
            .Select(c => new { c.Id, c.CreatedAt, c.UpdatedAt })
            .ToListAsync(cancellationToken);
        var shown = rows.Take(page.Limit).ToList();
        var ids = shown.Select(c => c.Id).ToList();
        var versions = (await db.CourseVersions.AsNoTracking()
                .Where(v => ids.Contains(v.CourseId))
                .Select(v => new { v.CourseId, v.Id, v.Language, v.VersionNo, v.State, v.Title, v.ReviewDueAt, v.IsMajorChange, v.SourceVersionId, Last = v.WorkflowLog.OrderByDescending(l => l.At).Select(l => new { l.UserId, l.At }).FirstOrDefault(), Experiences = v.Experiences.Select(e => e.Code).ToList() })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.CourseId);
        var facts = versions.ToDictionary(g => g.Key,
            g => g.Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State, v.IsMajorChange)).ToList());
        return new Page<CourseListItem>(
            [.. shown.Select(c => new CourseListItem(
                c.Id.Value, c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                    .Select(v => new CourseListVersion(v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title,
                        [.. v.Experiences.Select(e => e.Value).Order(StringComparer.Ordinal)], v.ReviewDueAt,
                        StaleCheck.IsStale(v.SourceVersionId?.Value, facts[v.CourseId])))],
                versions[c.Id].Where(v => v.Last is not null).OrderByDescending(v => v.Last!.At).Select(v => v.Last!.UserId).FirstOrDefault()))],
            page.NextCursor(rows, c => new UpdatedKey(c.UpdatedAt, c.Id.Value)));
    }
}
