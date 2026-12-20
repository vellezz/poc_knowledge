using Materials.Application.Features.Courses.CountCourses;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Courses.CountCourses;

internal sealed class CountCoursesHandler(MaterialsDbContext db, TimeProvider clock) : IRequestHandler<CountCoursesQuery, Result<CourseCounts>>
{
    public async Task<Result<CourseCounts>> Handle(CountCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!CourseCriteria.Create(query.Language, query.Experience, query.Q).TryGetValue(out var criteria, out var invalid)) return invalid;

        Task<int> In(VersionState state) => criteria.Matching(db, clock, state, null).CountAsync(cancellationToken);
        return new CourseCounts(
            await criteria.Matching(db, clock, null, null).CountAsync(cancellationToken),
            await criteria.Matching(db, clock, null, true).CountAsync(cancellationToken),
            await In(VersionState.Draft),
            await In(VersionState.InReview),
            await In(VersionState.Approved),
            await In(VersionState.Published),
            await In(VersionState.Withdrawn));
    }
}
