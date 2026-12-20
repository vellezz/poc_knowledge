using Materials.Infrastructure.Search.Editorial;
using Materials.Application.Features;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Courses.CountCourses;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Courses.CountCourses;

internal sealed class CountCoursesHandler(MaterialsDbContext db, TimeProvider clock, ICurrentUser user, EditorialSearch search) : IRequestHandler<CountCoursesQuery, Result<CourseCounts>>
{
    public async Task<Result<CourseCounts>> Handle(CountCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!CourseCriteria.Create(query.Language, query.Experience, query.Q).TryGetValue(out var criteria, out var invalid)) return invalid;
        if (query.Mine is true) criteria = criteria with { Editor = user.Subject };
        criteria = criteria with { Text = await search.MatchAsync(SubjectKind.Course, criteria.Q, cancellationToken) };

        IQueryable<Course> In(VersionState state) => criteria.Matching(db, clock, state, null);
        var (draft, inReview, approved, published, withdrawn) = (In(VersionState.Draft), In(VersionState.InReview), In(VersionState.Approved), In(VersionState.Published), In(VersionState.Withdrawn));
        var all = criteria.Matching(db, clock, null, null);
        var todo = criteria.Matching(db, clock, null, true);

        // All the numbers in one question to the database. Without a single course there is no row to hang them on, and they are all zero.
        var counts = await db.Courses.AsNoTracking().OrderBy(c => c.Id).Take(1)
            .Select(_ => new CourseCounts(all.Count(), todo.Count(), draft.Count(), inReview.Count(), approved.Count(), published.Count(), withdrawn.Count()))
            .FirstOrDefaultAsync(cancellationToken);
        // The bin ignores the filter that hides what is deleted, and that holds for a whole question, so it is asked apart.
        var deleted = await (criteria with { Deleted = true }).Matching(db, clock, null, null).CountAsync(cancellationToken);
        return (counts ?? new CourseCounts(0, 0, 0, 0, 0, 0, 0)) with { Deleted = deleted };
    }
}
