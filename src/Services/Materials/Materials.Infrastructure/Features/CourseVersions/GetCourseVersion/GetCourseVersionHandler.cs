using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.CourseVersions;
using Materials.Domain.Markup;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.CourseVersions.GetCourseVersion;

internal sealed class GetCourseVersionHandler(MaterialsDbContext db, IMarkupProcessor markup) : IRequestHandler<GetCourseVersionQuery, Result<CourseVersionDetail>>
{
    public async Task<Result<CourseVersionDetail>> Handle(GetCourseVersionQuery query, CancellationToken cancellationToken)
    {
        var versionId = CourseVersionId.From(query.VersionId);
        var version = await db.CourseVersions.AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Media).Include(v => v.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery()
            .SingleOrDefaultAsync(v => v.Id == versionId, cancellationToken);
        if (version is null) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");

        var isStale = await StaleCheck.IsStaleAsync<CourseVersion, CourseVersionId>(
            db.CourseVersions.Where(v => v.CourseId == version.CourseId), version.SourceVersionId?.Value, cancellationToken);
        return VersionDetails.From(version, markup.Process(version.Body.Markdown), isStale);
    }
}
