using Media.Domain;
using Media.Domain.BuildingBlocks;

namespace Media.Application.Ports;

/// <summary>Files that are not deleted; a deleted file is invisible to every method.</summary>
public interface IMediaFileRepository
{
    Task<MediaFile?> FindAsync(MediaCode code, CancellationToken ct);

    Task<IReadOnlyList<MediaFile>> FindManyAsync(IReadOnlyCollection<MediaCode> codes, CancellationToken ct);

    /// <summary>Newest first; <paramref name="name"/> is a part of the original file name; <paramref name="take"/> rows after <paramref name="after"/>.</summary>
    Task<IReadOnlyList<MediaFile>> ListAsync(MediaKind? kind, string? name, MediaPageKey? after, int take, CancellationToken ct);

    /// <summary>The longest waiting file whose next check is due, kept from other workers for <paramref name="lease"/>; null when none is due.</summary>
    Task<MediaFile?> ClaimForVimeoAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct);

    void Add(MediaFile file);

    /// <summary>Saves the tracked changes; a row changed by someone else in the meantime gives 409 concurrency_conflict.</summary>
    Task<Result> SaveChangesAsync(CancellationToken ct);
}

public sealed record MediaPageKey(DateTimeOffset CreatedAt, Guid Id);
