using Materials.Catalog.Application.Features.Courses;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Infrastructure.Queries.Versions;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Courses;

/// <summary>Odczyt wersji kursu dla panelu.</summary>
public sealed class CourseVersionQueries(CatalogDbContext db)
{
    /// <summary>Wersja ze wszystkimi polami, modułami i lekcjami; wersje usuniętych kursów są niewidoczne.</summary>
    public async Task<Result<CourseVersionDetail>> GetAsync(Guid versionId, CancellationToken ct)
    {
        var version = await LoadWithCollections(db.CourseVersions.AsNoTracking())
            .SingleOrDefaultAsync(v => v.Id == versionId, ct);
        if (version is null || !await ParentAliveAsync(version.CourseId, ct))
        {
            return Failure.NotFound($"Wersja {versionId} nie istnieje.");
        }

        var isStale = await StaleCheck.IsCourseStaleAsync(db, version.CourseId, version.SourceVersionId, ct);
        return VersionDetails.From(version, isStale);
    }

    /// <summary>
    /// Odczyt wersji i żywości rodzica to osobne polecenia, nie złączenie: odczyt wersji nie trzyma blokady, gdy czeka na
    /// wiersz rodzica zajęty przez zapis (rodzic -> wersja), więc nie wchodzi z nim w zakleszczenie.
    /// </summary>
    private Task<bool> ParentAliveAsync(Guid courseId, CancellationToken ct) => db.Courses.AnyAsync(c => c.Id == courseId, ct);

    private static IQueryable<CourseVersion> LoadWithCollections(IQueryable<CourseVersion> query)
        => query
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery();
}
