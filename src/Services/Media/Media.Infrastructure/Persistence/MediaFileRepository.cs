using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using Microsoft.EntityFrameworkCore;

namespace Media.Infrastructure.Persistence;

internal sealed class MediaFileRepository(MediaDbContext db) : IMediaFileRepository
{
    public const string ConcurrencyConflictCode = "concurrency_conflict";

    public Task<MediaFile?> FindAsync(MediaCode code, CancellationToken ct)
        => db.Files.SingleOrDefaultAsync(f => f.Id == code.Id, ct);

    public async Task<IReadOnlyList<MediaFile>> FindManyAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct)
    {
        if (codes.Count == 0) return [];
        var ids = codes.Select(c => c.Id).ToList();
        return await db.Files.AsNoTracking().Where(f => ids.Contains(f.Id)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MediaFile>> ListAsync(MediaKind? kind, string? name, MediaPageKey? after, int take, CancellationToken ct)
    {
        var files = db.Files.AsNoTracking();
        if (kind is { } wanted) files = files.Where(f => f.Kind == wanted);
        if (!string.IsNullOrWhiteSpace(name)) files = files.Where(f => f.OriginalFileName.Contains(name));
        if (after is not null)
            files = files.Where(f => f.CreatedAt < after.CreatedAt || (f.CreatedAt == after.CreatedAt && f.Id.CompareTo(after.Id) < 0));
        return await files.OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id).Take(take).ToListAsync(ct);
    }

    // Nothing is locked: the update is conditional on the time that was read, so of two workers one changes no row and looks further.
    public async Task<MediaFile?> ClaimForVimeoAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct)
    {
        while (true)
        {
            var due = await db.Files.AsNoTracking().Where(f => f.Vimeo!.NextCheckAt <= now)
                .OrderBy(f => f.Vimeo!.NextCheckAt).Select(f => new { f.Id, f.Vimeo!.NextCheckAt }).FirstOrDefaultAsync(ct);
            if (due is null) return null;

            var claimed = await db.Files.Where(f => f.Id == due.Id && f.Vimeo!.NextCheckAt == due.NextCheckAt)
                .ExecuteUpdateAsync(set => set.SetProperty(f => f.Vimeo!.NextCheckAt, now + lease), ct);
            if (claimed == 1 && await db.Files.SingleOrDefaultAsync(f => f.Id == due.Id, ct) is { } file) return file;
        }
    }

    public void Add(MediaFile file) => db.Files.Add(file);

    public async Task<Result> SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure.Conflict(ConcurrencyConflictCode, "Plik zmienił się w międzyczasie; pobierz go i spróbuj ponownie.");
        }
    }
}
