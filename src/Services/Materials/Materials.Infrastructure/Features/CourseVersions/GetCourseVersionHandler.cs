using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.CourseVersions;

/// <summary>Wersja kursu dla panelu ze wszystkimi polami, modułami i lekcjami; wersja usuniętego kursu to 404.</summary>
internal sealed class GetCourseVersionHandler(MaterialsReadDbContext db) : IRequestHandler<GetCourseVersion, Result<CourseVersionDetail>>
{
    public async Task<Result<CourseVersionDetail>> Handle(GetCourseVersion query, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(query.VersionId, cancellationToken);
        if (loaded is null || !await ParentAliveAsync(loaded.Version.CourseId, cancellationToken)) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");
        var isStale = await StaleCheck.IsCourseStaleAsync(db, loaded.Version.CourseId, loaded.Version.SourceVersionId, cancellationToken);
        return VersionDetails.From(loaded, isStale);
    }

    /// <summary>Wersja, jej experience, tagi, moduły i lekcje: zapytanie dzielone, osobne polecenie na każdą kolekcję.</summary>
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

    /// <summary>
    /// Odczyt wersji i żywości rodzica to osobne polecenia, nie złączenie: odczyt wersji nie trzyma blokady, gdy czeka na
    /// wiersz rodzica zajęty przez zapis (rodzic -> wersja), więc nie wchodzi z nim w zakleszczenie.
    /// </summary>
    private Task<bool> ParentAliveAsync(Guid courseId, CancellationToken ct) => db.Courses.AnyAsync(c => c.Id == courseId, ct);
}
