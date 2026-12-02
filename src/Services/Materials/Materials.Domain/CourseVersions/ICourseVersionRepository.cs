using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

/// <summary>Wersje kursów. Odczyty do zmiany są śledzone (całe agregaty z modułami i lekcjami); zapisuje jednostka pracy.</summary>
public interface ICourseVersionRepository
{
    /// <summary>Wersja żywego kursu; wersje usuniętego kursu są dla redakcji niewidoczne (<c>null</c>).</summary>
    Task<CourseVersion?> GetAsync(CourseVersionId id, CancellationToken ct);

    /// <summary>Opublikowana wersja linii (kurs + język), jeśli jest; w linii jest najwyżej jedna.</summary>
    Task<CourseVersion?> FindPublishedAsync(CourseId courseId, LanguageCode language, CancellationToken ct);

    /// <summary>Opublikowane wersje kursu we wszystkich językach.</summary>
    Task<IReadOnlyList<CourseVersion>> ListPublishedAsync(CourseId courseId, CancellationToken ct);

    /// <summary>Najwyższy numer wersji linii i to, czy jest w niej wersja otwarta.</summary>
    Task<VersionLine> GetLineAsync(CourseId courseId, LanguageCode language, CancellationToken ct);

    void Add(CourseVersion version);
}
