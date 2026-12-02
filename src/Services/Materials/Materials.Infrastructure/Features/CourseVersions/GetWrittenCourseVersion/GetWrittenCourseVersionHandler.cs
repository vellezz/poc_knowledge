using Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using GetWrittenCourseVersionQuery = Materials.Application.Features.CourseVersions.GetWrittenCourseVersion.GetWrittenCourseVersion;

namespace Materials.Infrastructure.Features.CourseVersions.GetWrittenCourseVersion;

internal sealed class GetWrittenCourseVersionHandler(MaterialsDbContext db) : IRequestHandler<GetWrittenCourseVersionQuery, Result<WrittenCourseVersion>>
{
    public async Task<Result<WrittenCourseVersion>> Handle(GetWrittenCourseVersionQuery query, CancellationToken cancellationToken)
    {
        var version = db.CourseVersions.Local.SingleOrDefault(v => v.Id == CourseVersionId.From(query.VersionId));
        if (version is null) return CourseVersionErrors.NotFound(query.VersionId);
        var isStale = await StaleCheck.IsCourseStaleAsync(db, version.CourseId, version.SourceVersionId?.Value, cancellationToken);
        return new WrittenCourseVersion(
            version.Id.Value, version.VersionNo.Value, EnumText.ToText(version.State), version.PublishedAt, Convert.ToBase64String(version.RowVersion), isStale);
    }
}
