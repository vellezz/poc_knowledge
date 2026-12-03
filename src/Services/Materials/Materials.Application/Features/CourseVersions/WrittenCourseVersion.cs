using Materials.Domain.Common;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions;

// Reads through to the aggregate instead of copying it: the transaction pipeline saves after the handler returns,
// and only then does the aggregate carry the row version assigned by the database.
public sealed class WrittenCourseVersion(CourseVersion version)
{
    public Guid Id => version.Id.Value;

    public int VersionNo => version.VersionNo.Value;

    public string State => EnumText.ToText(version.State);

    public DateTimeOffset? PublishedAt => version.PublishedAt;

    public string RowVersion => Convert.ToBase64String(version.RowVersion);
}
