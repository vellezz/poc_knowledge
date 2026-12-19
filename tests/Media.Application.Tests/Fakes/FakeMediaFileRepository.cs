namespace Media.Application.Tests.Fakes;

internal sealed class FakeMediaFileRepository : IMediaFileRepository
{
    private readonly List<MediaFile> _pending = [];

    public List<MediaFile> Saved { get; } = [];

    public Exception? FailOnSave { get; set; }

    public int Saves { get; private set; }

    public Task<MediaFile?> FindAsync(MediaCode code, CancellationToken ct)
        => Task.FromResult(Saved.Find(f => f.Id == code.Id && f.DeletedAt is null));

    public Task<IReadOnlyList<MediaFile>> FindManyAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<MediaFile>>(Saved.Where(f => f.DeletedAt is null && codes.Any(c => c.Id == f.Id)).ToList());

    public Task<IReadOnlyList<MediaFile>> ListAsync(MediaKind? kind, MediaPageKey? after, int take, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<MediaFile>>(Saved
            .Where(f => f.DeletedAt is null && (kind is null || f.Kind == kind))
            .OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id)
            .Where(f => after is null || f.CreatedAt < after.CreatedAt || (f.CreatedAt == after.CreatedAt && f.Id.CompareTo(after.Id) < 0))
            .Take(take).ToList());

    public void Add(MediaFile file) => _pending.Add(file);

    public Task<Result> SaveChangesAsync(CancellationToken ct)
    {
        if (FailOnSave is { } failure) throw failure;
        Saves++;
        Saved.AddRange(_pending);
        _pending.Clear();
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
