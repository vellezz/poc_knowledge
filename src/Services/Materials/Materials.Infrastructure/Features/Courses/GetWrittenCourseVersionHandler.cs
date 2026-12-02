using Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Features.Versions;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Write;
using MediatR;

namespace Materials.Infrastructure.Features.Courses;

/// <summary>Wersja kursu z jednostki pracy tego żądania (jak <see cref="GetWrittenVersionHandler"/>).</summary>
internal sealed class GetWrittenCourseVersionHandler(MaterialsWriteDbContext written, MaterialsReadDbContext read)
    : IRequestHandler<GetWrittenCourseVersion, Result<WrittenCourseVersion>>
{
    public async Task<Result<WrittenCourseVersion>> Handle(GetWrittenCourseVersion query, CancellationToken cancellationToken)
    {
        var version = written.CourseVersions.Local.SingleOrDefault(v => v.Id == CourseVersionId.From(query.VersionId));
        if (version is null) return CourseVersionErrors.NotFound(query.VersionId);
        var isStale = await StaleCheck.IsCourseStaleAsync(read, version.CourseId.Value, version.SourceVersionId?.Value, cancellationToken);
        return new WrittenCourseVersion(
            version.Id.Value, version.VersionNo.Value, EnumText.ToText(version.State), version.PublishedAt, Convert.ToBase64String(version.RowVersion), isStale);
    }
}
