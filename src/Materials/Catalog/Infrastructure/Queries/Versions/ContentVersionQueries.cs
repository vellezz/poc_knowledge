using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Versions;

/// <summary>Odczyt wersji materiału dla panelu.</summary>
public sealed class ContentVersionQueries(CatalogDbContext db)
{
    /// <summary>Wersja ze wszystkimi polami i kolekcjami; wersje usuniętych materiałów są niewidoczne.</summary>
    public async Task<Result<VersionDetail>> GetAsync(Guid versionId, CancellationToken ct)
    {
        var version = await LoadWithCollections(db.ContentVersions.AsNoTracking())
            .SingleOrDefaultAsync(v => v.Id == versionId, ct);
        if (version is null || !await ParentAliveAsync(version.ContentId, ct))
        {
            return Failure.NotFound($"Wersja {versionId} nie istnieje.");
        }

        var isStale = await StaleCheck.IsStaleAsync(db, version.ContentId, version.SourceVersionId, ct);
        return VersionDetails.From(version, isStale);
    }

    /// <summary>
    /// Odczyt wersji i żywości rodzica to osobne polecenia, nie złączenie: odczyt wersji nie trzyma blokady, gdy czeka na
    /// wiersz rodzica zajęty przez zapis (rodzic -> wersja), więc nie wchodzi z nim w zakleszczenie.
    /// </summary>
    private Task<bool> ParentAliveAsync(Guid contentId, CancellationToken ct) => db.Contents.AnyAsync(c => c.Id == contentId, ct);

    private static IQueryable<ContentVersion> LoadWithCollections(IQueryable<ContentVersion> query)
        => query
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
            .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media)
            .AsSplitQuery();
}
