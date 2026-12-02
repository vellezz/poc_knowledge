using Materials.Domain.Common;

namespace Materials.Domain.Contents;

/// <summary>Materiały. Odczyty do zmiany są śledzone; zapisuje jednostka pracy.</summary>
public interface IContentRepository
{
    /// <summary>Żywy materiał do zmiany; usunięty albo nieistniejący to <c>null</c>.</summary>
    Task<Content?> GetAsync(ContentId id, CancellationToken ct);

    /// <summary>Czy slug jest zajęty, także przez usunięty materiał.</summary>
    Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct);

    /// <summary>
    /// Quizy sprawdzające materiał wg <see cref="ContentUsage"/>; gdy żadnego nie ma — także żywe kursy, w których materiał
    /// jest lekcją (osobne polecenie).
    /// </summary>
    Task<ContentUsage> FindUsageAsync(ContentId id, CancellationToken ct);

    void Add(Content content);
}
