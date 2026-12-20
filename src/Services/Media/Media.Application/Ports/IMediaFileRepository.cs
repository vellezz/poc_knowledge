using Media.Domain;
using Media.Domain.BuildingBlocks;

namespace Media.Application.Ports;

/// <summary>Files that are not in the bin, unless a method says otherwise.</summary>
public interface IMediaFileRepository
{
    Task<MediaFile?> FindAsync(MediaCode code, CancellationToken ct);

    /// <summary>A file of the bin.</summary>
    Task<MediaFile?> FindInBinAsync(MediaCode code, CancellationToken ct);

    /// <summary>To read only. With <paramref name="withBin"/> also the files of the bin, for the editor who looks into it.</summary>
    Task<IReadOnlyList<MediaFile>> FindManyAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct, bool withBin = false);

    /// <summary>To change.</summary>
    Task<IReadOnlyList<MediaFile>> FindManyToChangeAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct);

    /// <summary>Every label in use, by name.</summary>
    Task<IReadOnlyList<MediaLabelCount>> LabelsAsync(CancellationToken ct);

    Task<IReadOnlyList<MediaFile>> ListAsync(MediaFilter filter, MediaView view, MediaSort sort, MediaPageKey? after, int take, CancellationToken ct);

    /// <summary>How many files each view has.</summary>
    Task<MediaCounts> CountAsync(MediaFilter filter, CancellationToken ct);

    /// <summary>The longest waiting file whose next check is due, kept from other workers for <paramref name="lease"/>; null when none is due.</summary>
    Task<MediaFile?> ClaimForVimeoAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct);

    /// <summary>Reads a tracked file again after a conflict; false when its row is gone.</summary>
    Task<bool> ReloadAsync(MediaFile file, CancellationToken ct);

    void Add(MediaFile file);

    /// <summary>The row goes for good.</summary>
    void Remove(MediaFile file);

    /// <summary>Saves the tracked changes; a row changed by someone else in the meantime gives 409 concurrency_conflict.</summary>
    Task<Result> SaveChangesAsync(CancellationToken ct);
}

public sealed record MediaPageKey(MediaSort Sort, DateTimeOffset CreatedAt, string Name, long SizeBytes, Guid Id)
{
    public static MediaPageKey Of(MediaFile file, MediaSort sort) => new(sort, file.CreatedAt, file.OriginalFileName, file.SizeBytes, file.Id);
}
