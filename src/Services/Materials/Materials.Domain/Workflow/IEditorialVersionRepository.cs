using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Workflow;

public interface IEditorialVersionRepository<TVersion, TId, TSubjectId>
    where TVersion : EditorialVersion<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
{
    Task<TVersion?> GetAsync(TId id, CancellationToken ct);

    Task<TVersion?> GetForRevisionAsync(TId id, CancellationToken ct);

    Task<TVersion?> FindPublishedAsync(TSubjectId subjectId, LanguageCode language, CancellationToken ct);

    Task<IReadOnlyList<TVersion>> ListPublishedAsync(TSubjectId subjectId, CancellationToken ct);

    Task<VersionLine> GetLineAsync(TSubjectId subjectId, LanguageCode language, CancellationToken ct);

    Task<bool> IsStaleAsync(TVersion version, CancellationToken ct);

    Task<bool> IsSourceOfAnotherAsync(TId id, CancellationToken ct);

    /// <summary>The newest version of the language this one was translated from that has ever been published; null when there is none.</summary>
    Task<TId?> FindCurrentSourceAsync(TVersion version, CancellationToken ct);

    /// <summary>The approved versions whose planned time of publication has come, the earliest first.</summary>
    Task<IReadOnlyList<TVersion>> ListDueForPublicationAsync(DateTimeOffset now, int atMost, CancellationToken ct);

    void Add(TVersion version);

    void Remove(TVersion version);
}
