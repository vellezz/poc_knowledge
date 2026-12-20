using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using Microsoft.EntityFrameworkCore;

namespace Media.Infrastructure.Persistence;

internal sealed class MediaFileRepository(MediaDbContext db) : IMediaFileRepository
{
    public const string ConcurrencyConflictCode = "concurrency_conflict";

    private const string NameCollation = "Polish_100_CI_AS";

    // Unlike the Polish one, it also finds "nałóg" by "nalog".
    private const string SearchCollation = "Latin1_General_100_CI_AI";

    public Task<MediaFile?> FindAsync(MediaCode code, CancellationToken ct)
        => db.Files.SingleOrDefaultAsync(f => f.Id == code.Id, ct);

    public Task<MediaFile?> FindInBinAsync(MediaCode code, CancellationToken ct)
        => db.Files.IgnoreQueryFilters().SingleOrDefaultAsync(f => f.Id == code.Id && f.DeletedAt != null, ct);

    public async Task<IReadOnlyList<MediaFile>> FindManyAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct, bool withBin = false)
    {
        if (codes.Count == 0) return [];
        var ids = codes.Select(c => c.Id).ToList();
        var files = withBin ? db.Files.IgnoreQueryFilters() : db.Files;
        return await files.AsNoTracking().Where(f => ids.Contains(f.Id)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MediaFile>> FindManyToChangeAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct)
    {
        if (codes.Count == 0) return [];
        var ids = codes.Select(c => c.Id).ToList();
        return await db.Files.Where(f => ids.Contains(f.Id)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MediaLabelCount>> LabelsAsync(CancellationToken ct)
    {
        var labels = await db.Files.AsNoTracking().SelectMany(f => f.Labels).GroupBy(l => l.Name)
            .Select(g => new { Name = g.Key, Files = g.Count() }).ToListAsync(ct);
        return [.. labels.Select(l => new MediaLabelCount(l.Name.Value, l.Files)).OrderBy(l => l.Name, StringComparer.Ordinal)];
    }

    public async Task<IReadOnlyList<MediaFile>> ListAsync(
        MediaFilter filter, MediaView view, MediaSort sort, MediaPageKey? after, int take, CancellationToken ct)
    {
        var files = In(view, Matching(filter, view == MediaView.Bin), filter);
        if (after is not null) files = After(files, sort, after);
        var sorted = sort switch
        {
            MediaSort.Oldest => files.OrderBy(f => f.CreatedAt).ThenBy(f => f.Id),
            MediaSort.Name => files.OrderBy(f => EF.Functions.Collate(f.OriginalFileName, NameCollation)).ThenBy(f => f.Id),
            MediaSort.Largest => files.OrderByDescending(f => f.SizeBytes).ThenByDescending(f => f.Id),
            _ => files.OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id),
        };
        // The texts, labels and versions of a page each in a question of their own: joined in one, every file comes back once
        // for every combination of them.
        return await sorted.Take(take).AsSplitQuery().ToListAsync(ct);
    }

    public async Task<MediaCounts> CountAsync(MediaFilter filter, CancellationToken ct)
    {
        var files = Matching(filter, bin: false);
        return new MediaCounts(
            await files.CountAsync(ct),
            await In(MediaView.Undescribed, files, filter).CountAsync(ct),
            await In(MediaView.Unused, files, filter).CountAsync(ct),
            await In(MediaView.Preparing, files, filter).CountAsync(ct),
            await In(MediaView.Expired, files, filter).CountAsync(ct),
            await Matching(filter, bin: true).CountAsync(ct));
    }

    // The lists of codes have no limit, so each goes as one parameter.
    private IQueryable<MediaFile> Matching(MediaFilter filter, bool bin)
    {
        var files = bin ? db.Files.IgnoreQueryFilters().AsNoTracking().Where(f => f.DeletedAt != null) : db.Files.AsNoTracking();
        if (filter.Label is { } label) files = files.Where(f => f.Labels.Any(l => l.Name == label));
        if (filter.Kind is { } kind) files = files.Where(f => f.Kind == kind);
        if (filter.SizeBytes is { } size) files = files.Where(f => f.SizeBytes == size);
        if (filter.Among is { } among) files = files.Where(f => EF.Parameter(among).Contains(f.Id));
        foreach (var word in filter.Words)
        {
            files = files.Where(f => EF.Functions.Collate(f.OriginalFileName, SearchCollation).Contains(word)
                || f.Texts.Any(t => EF.Functions.Collate(t.Alt!, SearchCollation).Contains(word) || EF.Functions.Collate(t.Caption!, SearchCollation).Contains(word)));
        }

        return files;
    }

    private static IQueryable<MediaFile> In(MediaView view, IQueryable<MediaFile> files, MediaFilter filter) => view switch
    {
        MediaView.Undescribed => files.Where(f => f.Kind == MediaKind.Image && !f.Texts.Any(t => t.Language == filter.Language && t.Alt != null)),
        MediaView.Unused => files.Where(f => !EF.Parameter(filter.Used).Contains(f.Id)),
        MediaView.Preparing => files.Where(f => f.Vimeo != null && f.Vimeo.State != VimeoState.Ready),
        MediaView.Expired => files.Where(f => f.RightsExpireOn < filter.Today),
        _ => files,
    };

    private static IQueryable<MediaFile> After(IQueryable<MediaFile> files, MediaSort sort, MediaPageKey after) => sort switch
    {
        MediaSort.Oldest => files.Where(f => f.CreatedAt > after.CreatedAt || (f.CreatedAt == after.CreatedAt && f.Id.CompareTo(after.Id) > 0)),
        MediaSort.Name => files.Where(f => string.Compare(EF.Functions.Collate(f.OriginalFileName, NameCollation), after.Name) > 0
            || (EF.Functions.Collate(f.OriginalFileName, NameCollation) == after.Name && f.Id.CompareTo(after.Id) > 0)),
        MediaSort.Largest => files.Where(f => f.SizeBytes < after.SizeBytes || (f.SizeBytes == after.SizeBytes && f.Id.CompareTo(after.Id) < 0)),
        _ => files.Where(f => f.CreatedAt < after.CreatedAt || (f.CreatedAt == after.CreatedAt && f.Id.CompareTo(after.Id) < 0)),
    };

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

    public async Task<bool> ReloadAsync(MediaFile file, CancellationToken ct)
    {
        var entry = db.Entry(file);
        await entry.ReloadAsync(ct);
        if (entry.State == EntityState.Detached) return false;
        if (entry.Reference(f => f.Vimeo).TargetEntry is { } vimeo) await vimeo.ReloadAsync(ct);
        return true;
    }

    public void Add(MediaFile file) => db.Files.Add(file);

    public void Remove(MediaFile file) => db.Files.Remove(file);

    // Two editors who add the same label or the same language at once: the second one is told to read the file again.
    private static bool IsUniqueViolation(DbUpdateException exception)
        => exception.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 };

    public async Task<Result> SaveChangesAsync(CancellationToken ct)
    {
        // Labels, texts and versions live in their own tables, so a change of them alone would not move the version of the row
        // and two editors would not see each other. A file whose parts changed is saved as changed itself.
        foreach (var part in db.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged && e.Metadata.IsOwned()).ToList())
        {
            var owner = part.Metadata.FindOwnership()!;
            var file = db.ChangeTracker.Entries<MediaFile>().FirstOrDefault(f => owner.PrincipalKey.Properties
                .Zip(owner.Properties, (key, foreign) => Equals(f.Property(key.Name).CurrentValue, part.Property(foreign.Name).CurrentValue)).All(same => same));
            if (file is { State: EntityState.Unchanged }) file.Property(f => f.OriginalFileName).IsModified = true;
        }

        try
        {
            await db.SaveChangesAsync(ct);
            return Result.Success();
        }
        catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException || IsUniqueViolation(exception))
        {
            return Failure.Conflict(ConcurrencyConflictCode, "Plik zmienił się w międzyczasie; pobierz go i spróbuj ponownie.");
        }
    }
}
