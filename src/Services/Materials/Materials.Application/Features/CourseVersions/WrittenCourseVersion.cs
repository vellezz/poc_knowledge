using Materials.Application.Editorial;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions;

public sealed record WrittenCourseVersion(Guid Id, int VersionNo, string State, DateTimeOffset? PublishedAt, string RowVersion)
{
    public static WrittenCourseVersion From(CourseVersion version)
        => new(version.Id.Value, version.VersionNo.Value, EnumText.ToText(version.State), version.PublishedAt, RowVersionText.Format(version.RowVersion));
}
