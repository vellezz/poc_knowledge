using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using GetCourseVersionQuery = Materials.Application.Features.CourseVersions.GetCourseVersion.GetCourseVersion;

namespace Materials.Infrastructure.Features.CourseVersions.GetCourseVersion;

internal sealed class GetCourseVersionHandler(MaterialsDbContext db) : IRequestHandler<GetCourseVersionQuery, Result<CourseVersionDetail>>
{
    public async Task<Result<CourseVersionDetail>> Handle(GetCourseVersionQuery query, CancellationToken cancellationToken)
    {
        var versionId = CourseVersionId.From(query.VersionId);
        var version = await db.CourseVersions.AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery()
            .SingleOrDefaultAsync(v => v.Id == versionId, cancellationToken);
        if (version is null || !await db.Courses.AnyAsync(c => c.Id == version.CourseId && !c.IsDeleted, cancellationToken))
            return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");

        var isStale = await StaleCheck.IsCourseStaleAsync(db, version.CourseId, version.SourceVersionId?.Value, cancellationToken);
        return VersionDetails.From(version, isStale);
    }
}
