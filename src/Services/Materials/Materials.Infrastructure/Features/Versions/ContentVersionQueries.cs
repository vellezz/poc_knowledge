using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Infrastructure.Persistence.Read;
using Materials.Domain.BuildingBlocks;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Versions;

/// <summary>Odczyt wersji materiału dla panelu.</summary>
public sealed class ContentVersionQueries(MaterialsReadDbContext db)
{
    /// <summary>Wersja ze wszystkimi polami i kolekcjami; wersje usuniętych materiałów są niewidoczne.</summary>
    public async Task<Result<VersionDetail>> GetAsync(Guid versionId, CancellationToken ct)
    {
        var loaded = await LoadAsync(versionId, ct);
        if (loaded is null || !await ParentAliveAsync(loaded.Version.ContentId, ct))
        {
            return Failure.NotFound($"Wersja {versionId} nie istnieje.");
        }

        var isStale = await StaleCheck.IsStaleAsync(db, loaded.Version.ContentId, loaded.Version.SourceVersionId, ct);
        return VersionDetails.From(loaded, isStale);
    }

    /// <summary>Wersja i jej kolekcje: zapytanie dzielone, osobne polecenie na wersję i na każdą kolekcję.</summary>
    private Task<ContentVersionWithChildren?> LoadAsync(Guid versionId, CancellationToken ct)
        => db.ContentVersions
            .Where(v => v.Id == versionId)
            .Select(v => new ContentVersionWithChildren(
                v,
                db.ContentVersionExperiences.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionTags.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionPeople.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionSources.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionFollowUps.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionReferences.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionMedia.Where(x => x.VersionId == v.Id).ToList()))
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

    /// <summary>
    /// Odczyt wersji i żywości rodzica to osobne polecenia, nie złączenie: odczyt wersji nie trzyma blokady, gdy czeka na
    /// wiersz rodzica zajęty przez zapis (rodzic -> wersja), więc nie wchodzi z nim w zakleszczenie.
    /// </summary>
    private Task<bool> ParentAliveAsync(Guid contentId, CancellationToken ct) => db.Contents.AnyAsync(c => c.Id == contentId, ct);
}
