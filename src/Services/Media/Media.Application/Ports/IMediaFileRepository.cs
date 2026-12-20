using Media.Domain;
using Media.Domain.BuildingBlocks;

namespace Media.Application.Ports;

/// <summary>Files that are not deleted; a deleted file is invisible to every method.</summary>
public interface IMediaFileRepository
{
    Task<MediaFile?> FindAsync(MediaCode code, CancellationToken ct);

    Task<IReadOnlyList<MediaFile>> FindManyAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct);

    Task<IReadOnlyList<MediaFile>> ListAsync(MediaFilter filter, MediaView view, MediaSort sort, MediaPageKey? after, int take, CancellationToken ct);

    /// <summary>How many files each view has.</summary>
    Task<MediaCounts> CountAsync(MediaFilter filter, CancellationToken ct);

    /// <summary>The longest waiting file whose next check is due, kept from other workers for <paramref name="lease"/>; null when none is due.</summary>
    Task<MediaFile?> ClaimForVimeoAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct);

    void Add(MediaFile file);

    /// <summary>Saves the tracked changes; a row changed by someone else in the meantime gives 409 concurrency_conflict.</summary>
    Task<Result> SaveChangesAsync(CancellationToken ct);
}

public sealed record MediaPageKey(MediaSort Sort, DateTimeOffset CreatedAt, string Name, long SizeBytes, Guid Id)
{
    public static MediaPageKey Of(MediaFile file, MediaSort sort) => new(sort, file.CreatedAt, file.OriginalFileName, file.SizeBytes, file.Id);
}
