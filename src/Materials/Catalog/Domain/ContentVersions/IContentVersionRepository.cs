using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Workflow;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>Wersje materiałów: operacje wspólne z wersjami kursów i opublikowanie materiałów w języku.</summary>
public interface IContentVersionRepository : IEditorialVersionRepository<ContentVersion, ContentVersionId, ContentId>
{
    /// <summary>Spośród <paramref name="contentIds"/> nieusunięte materiały z opublikowaną wersją w języku <paramref name="language"/>.</summary>
    Task<IReadOnlySet<Guid>> PublishedInAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct);
}
