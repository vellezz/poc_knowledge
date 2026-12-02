using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.CourseVersions;

internal sealed class GetCourseVersionHandler(MaterialsReadDbContext db) : IRequestHandler<GetCourseVersion, Result<CourseVersionDetail>>
{
    public async Task<Result<CourseVersionDetail>> Handle(GetCourseVersion query, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(query.VersionId, cancellationToken);
        if (loaded is null || !await ParentAliveAsync(loaded.Version.CourseId, cancellationToken)) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");
        var isStale = await StaleCheck.IsCourseStaleAsync(db, loaded.Version.CourseId, loaded.Version.SourceVersionId, cancellationToken);
        return VersionDetails.From(loaded, isStale);
    }

    private Task<CourseVersionWithChildren?> LoadAsync(Guid versionId, CancellationToken ct)
        => db.CourseVersions
            .Where(v => v.Id == versionId)
            .Select(v => new CourseVersionWithChildren(
                v,
                db.CourseVersionExperiences.Where(x => x.VersionId == v.Id).ToList(),
                db.CourseVersionTags.Where(x => x.VersionId == v.Id).ToList(),
                db.CourseModules.Where(m => m.CourseVersionId == v.Id)
                    .Select(m => new CourseModuleWithLessons(m, db.Lessons.Where(l => l.CourseModuleId == m.Id).ToList()))
                    .ToList()))
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

    private Task<bool> ParentAliveAsync(Guid courseId, CancellationToken ct) => db.Courses.AnyAsync(c => c.Id == courseId, ct);
}
