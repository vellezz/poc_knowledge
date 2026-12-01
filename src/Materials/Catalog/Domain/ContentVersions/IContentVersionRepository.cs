using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Workflow;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>Wersje materiałów: operacje wspólne z wersjami kursów i opublikowanie materiałów w języku.</summary>
public interface IContentVersionRepository : IEditorialVersionRepository<ContentVersion, ContentVersionId, ContentId>
{
    /// <summary>
    /// Wersja żywego materiału do zmiany metodami agregatu; zmiany zapisze jednostka pracy, o ile wiersz wersji nie zmienił
    /// się od tego odczytu. Wersje usuniętego materiału są dla redakcji niewidoczne (<c>null</c>).
    /// </summary>
    Task<ContentVersion?> GetAsync(ContentVersionId id, CancellationToken ct);

    /// <summary>Opublikowana wersja linii (materiał + język) do zmiany, jeśli jest; w linii jest najwyżej jedna.</summary>
    Task<ContentVersion?> FindPublishedAsync(ContentId contentId, LanguageCode language, CancellationToken ct);

    /// <summary>Spośród <paramref name="contentIds"/> nieusunięte materiały z opublikowaną wersją w języku <paramref name="language"/>.</summary>
    Task<IReadOnlySet<Guid>> PublishedInAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct);
}
