using System.Linq.Expressions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

internal sealed class ContentVersionRepository(CatalogWriteDbContext db)
    : EditorialVersionRepository<ContentVersion, ContentVersionId, ContentId>(db), IContentVersionRepository
{
    protected override DbSet<ContentVersion> Versions => Db.ContentVersions;

    protected override Expression<Func<ContentVersion, bool>> ById(ContentVersionId id) => v => v.Id == id;

    protected override Expression<Func<ContentVersion, bool>> ByIds(IReadOnlyCollection<ContentVersionId> ids) => v => ids.Contains(v.Id);

    protected override Expression<Func<ContentVersion, bool>> OfParent(ContentId parentId) => v => v.ContentId == parentId;

    protected override Expression<Func<ContentVersion, bool>> InLine(ContentId parentId, LanguageCode language)
        => v => v.ContentId == parentId && v.Language == language;

    protected override Expression<Func<ContentVersion, bool>> PeersOf(ContentVersion version)
    {
        var (contentId, language, id) = (version.ContentId, version.Language, version.Id);
        return v => v.ContentId == contentId && v.Language == language && v.Id != id;
    }

    protected override IQueryable<ContentVersion> WithCollections(IQueryable<ContentVersion> query)
        => query
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
            .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media)
            .AsSplitQuery();

    public async Task<ContentVersion?> GetAsync(ContentVersionId id, CancellationToken ct)
    {
        // Wersja i żywość materiału to dwa odczyty, nie złączenie: odczyt wersji nie czeka wtedy z własną blokadą na wiersz
        // materiału zajęty przez inny zapis.
        var version = await WithCollections(Versions).SingleOrDefaultAsync(v => v.Id == id, ct);
        return version is not null && await Db.Contents.AnyAsync(c => c.Id == version.ContentId && !c.IsDeleted, ct) ? version : null;
    }

    public Task<ContentVersion?> FindPublishedAsync(ContentId contentId, LanguageCode language, CancellationToken ct)
        => WithCollections(Versions).SingleOrDefaultAsync(
            v => v.ContentId == contentId && v.Language == language && v.State == VersionState.Published, ct);

    public async Task<IReadOnlySet<Guid>> PublishedInAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct)
    {
        var ids = contentIds.Select(ContentId.From).ToList();
        var published = await Versions.AsNoTracking()
            .Where(v => ids.Contains(v.ContentId) && v.Language == language && v.State == VersionState.Published)
            .Where(v => Db.Contents.Any(c => c.Id == v.ContentId && !c.IsDeleted))
            .Select(v => v.ContentId).Distinct().ToListAsync(ct);
        return published.Select(id => id.Value).ToHashSet();
    }
}
