using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

internal sealed class ContentRepository(CatalogWriteDbContext db) : IContentRepository
{
    public async Task<Content?> FindAsync(ContentId id, CancellationToken ct)
    {
        var content = await db.Contents.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && !c.IsDeleted, ct);
        return content is null ? null : db.Enlist(content);
    }

    public Task<Content?> GetAsync(ContentId id, CancellationToken ct)
        => db.Contents.SingleOrDefaultAsync(c => c.Id == id && !c.IsDeleted, ct);

    /// <summary>
    /// Niezmiennik „żadnej opublikowanej wersji usuniętego materiału” bez blokady: wiersz materiału trafia do zapisu jednostki
    /// pracy bez zmiany danych, więc zapis sprawdza jego <c>rowversion</c> z odczytu (przegrywa z równoległym usunięciem)
    /// i nadaje nowy (równoległa publikacja albo usunięcie oparte na starym odczycie przegra).
    /// </summary>
    public void RequireUnchangedOnSave(Content content)
        => db.Entry(content).Property(c => c.UpdatedAt).IsModified = true;

    public Task<bool> ExistsAsync(ContentId id, CancellationToken ct) => db.Contents.AnyAsync(c => c.Id == id && !c.IsDeleted, ct);

    public Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct) => db.Contents.AnyAsync(c => c.Slug == slug, ct);

    public void Add(Content content) => db.Contents.Add(content);

    public async Task<bool> TouchAsync(ContentId id, DateTimeOffset now, CancellationToken ct)
        => await db.Contents.Where(c => c.Id == id && !c.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAt, now), ct) > 0;

    public Task<bool> LockSharedAsync(ContentId id, CancellationToken ct)
        => ParentLock.AcquireSharedAsync<Content>(db, id.Value, nameof(Content.Id), nameof(Content.IsDeleted), ct);

    public async Task<bool> TryClaimDeletionAsync(ContentId id, DateTimeOffset now, CancellationToken ct)
        => await db.Contents.Where(c => c.Id == id && !c.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true).SetProperty(c => c.UpdatedAt, now), ct) > 0;

    public async Task<ContentUsage> FindUsageAsync(ContentId id, CancellationToken ct)
    {
        var quizIds = await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == id && v.State != ContentUsage.IgnoredVersionState)
            .SelectMany(v => v.References)
            .Where(r => r.Kind == ContentUsage.CheckingKind && r.Role == ContentUsage.CheckingRole && r.ExternalId != null)
            .Select(r => r.ExternalId!.Value).Distinct().ToListAsync(ct);
        if (quizIds.Count > 0)
        {
            return new ContentUsage(quizIds, []);
        }

        var liveStates = ContentUsage.LiveCourseStates;
        var courseIds = await db.CourseVersions.AsNoTracking()
            .Where(v => liveStates.Contains(v.State) && db.Courses.Any(c => c.Id == v.CourseId && !c.IsDeleted))
            .SelectMany(v => v.Modules.SelectMany(m => m.Lessons).Where(l => l.ContentId == id).Select(_ => v.CourseId))
            .Distinct().ToListAsync(ct);
        return new ContentUsage([], [.. courseIds.Select(c => c.Value)]);
    }
}
