using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

public interface ICourseVersionRepository
{
    Task<CourseVersion?> GetAsync(CourseVersionId id, CancellationToken ct);

    Task<CourseVersion?> GetForRevisionAsync(CourseVersionId id, byte[] expectedRowVersion, CancellationToken ct);

    Task<CourseVersion?> FindPublishedAsync(CourseId courseId, LanguageCode language, CancellationToken ct);

    Task<IReadOnlyList<CourseVersion>> ListPublishedAsync(CourseId courseId, CancellationToken ct);

    Task<VersionLine> GetLineAsync(CourseId courseId, LanguageCode language, CancellationToken ct);

    Task<bool> IsStaleAsync(CourseVersion version, CancellationToken ct);

    void Add(CourseVersion version);
}
