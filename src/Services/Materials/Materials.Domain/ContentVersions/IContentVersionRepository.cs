using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

/// <summary>Wersje materiałów. Odczyty do zmiany są śledzone (całe agregaty z kolekcjami); zapisuje jednostka pracy.</summary>
public interface IContentVersionRepository
{
    /// <summary>Wersja żywego materiału; wersje usuniętego materiału są dla redakcji niewidoczne (<c>null</c>).</summary>
    Task<ContentVersion?> GetAsync(ContentVersionId id, CancellationToken ct);

    /// <summary>Opublikowana wersja linii (materiał + język), jeśli jest; w linii jest najwyżej jedna.</summary>
    Task<ContentVersion?> FindPublishedAsync(ContentId contentId, LanguageCode language, CancellationToken ct);

    /// <summary>Opublikowane wersje materiału we wszystkich językach.</summary>
    Task<IReadOnlyList<ContentVersion>> ListPublishedAsync(ContentId contentId, CancellationToken ct);

    /// <summary>Najwyższy numer wersji linii i to, czy jest w niej wersja otwarta.</summary>
    Task<VersionLine> GetLineAsync(ContentId contentId, LanguageCode language, CancellationToken ct);

    /// <summary>Spośród <paramref name="contentIds"/> nieusunięte materiały z opublikowaną wersją w języku <paramref name="language"/>.</summary>
    Task<IReadOnlySet<Guid>> PublishedInAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct);

    void Add(ContentVersion version);
}
