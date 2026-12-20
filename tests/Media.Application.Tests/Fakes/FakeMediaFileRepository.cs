namespace Media.Application.Tests.Fakes;

internal sealed class FakeMediaFileRepository : IMediaFileRepository
{
    private readonly List<MediaFile> _pending = [];
    private readonly List<MediaFile> _removed = [];

    public List<MediaFile> Saved { get; } = [];

    public Exception? FailOnSave { get; set; }

    /// <summary>The row has been changed or deleted by someone else.</summary>
    public bool ConflictOnSave { get; set; }

    public int Saves { get; private set; }

    public Task<MediaFile?> FindAsync(MediaCode code, CancellationToken ct)
        => Task.FromResult(Saved.Find(f => f.Id == code.Id && f.DeletedAt is null));

    public Task<MediaFile?> FindInBinAsync(MediaCode code, CancellationToken ct)
        => Task.FromResult(Saved.Find(f => f.Id == code.Id && f.DeletedAt is not null));

    public Task<IReadOnlyList<MediaFile>> FindManyAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct, bool withBin = false)
        => Task.FromResult<IReadOnlyList<MediaFile>>(Saved.Where(f => (withBin || f.DeletedAt is null) && codes.Any(c => c.Id == f.Id)).ToList());

    public Task<IReadOnlyList<MediaFile>> FindManyToChangeAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct)
        => FindManyAsync(codes, ct);

    public Task<IReadOnlyList<MediaLabelCount>> LabelsAsync(CancellationToken ct)
        => Task.FromResult<IReadOnlyList<MediaLabelCount>>(Saved.Where(f => f.DeletedAt is null).SelectMany(f => f.Labels).GroupBy(l => l.Name.Value)
            .Select(g => new MediaLabelCount(g.Key, g.Count())).OrderBy(l => l.Name, StringComparer.Ordinal).ToList());

    /// <summary>Only the kind and the newest first; the rest is the work of the database.</summary>
    public Task<IReadOnlyList<MediaFile>> ListAsync(MediaFilter filter, MediaView view, MediaSort sort, MediaPageKey? after, int take, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<MediaFile>>(Saved
            .Where(f => f.DeletedAt is null && (filter.Kind is null || f.Kind == filter.Kind))
            .OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id)
            .Where(f => after is null || f.CreatedAt < after.CreatedAt || (f.CreatedAt == after.CreatedAt && f.Id.CompareTo(after.Id) < 0))
            .Take(take).ToList());

    public Task<MediaCounts> CountAsync(MediaFilter filter, CancellationToken ct) => throw new NotSupportedException();

    public Task<MediaFile?> ClaimForVimeoAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct)
    {
        var file = Saved.Where(f => f.DeletedAt is null && f.Vimeo?.NextCheckAt <= now).MinBy(f => f.Vimeo!.NextCheckAt);
        file?.RetryVimeoAt(now + lease, countsAsAttempt: false);
        return Task.FromResult(file);
    }

    public void Add(MediaFile file) => _pending.Add(file);

    public void Remove(MediaFile file) => _removed.Add(file);

    /// <summary>Whether a file whose save met a conflict is still there; reading it again ends the conflict.</summary>
    public bool StillThere { get; set; }

    public Task<bool> ReloadAsync(MediaFile file, CancellationToken ct)
    {
        if (StillThere) ConflictOnSave = false;
        return Task.FromResult(StillThere);
    }

    public Task<Result> SaveChangesAsync(CancellationToken ct)
    {
        if (FailOnSave is { } failure) throw failure;
        if (ConflictOnSave) return Task.FromResult<Result>(Failure.Conflict("concurrency_conflict", "zmienione"));
        Saves++;
        Saved.AddRange(_pending);
        _pending.Clear();
        Saved.RemoveAll(_removed.Contains);
        _removed.Clear();
        return Task.FromResult(Result.Success());
    }

    public MediaFile Seed(string contentType, long size = 100, DateTimeOffset? createdAt = null)
    {
        var code = MediaCode.New();
        var file = MediaFile.Upload(code, $"files/{code.Value}", MediaContentType.Create(contentType).Ok(), size, "plik", "redaktor-1", createdAt ?? FakeClock.T0).Ok();
        Saved.Add(file);
        return file;
    }
}
