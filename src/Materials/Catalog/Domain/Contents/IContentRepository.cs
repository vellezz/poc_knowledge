using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Workflow;

namespace Materials.Catalog.Domain.Contents;

/// <summary>Materiały: operacje wspólne z kursami (<see cref="IEditorialParentRepository{TParent, TParentId}"/>) i użycia materiału.</summary>
public interface IContentRepository : IEditorialParentRepository<Content, ContentId>
{
    /// <summary>
    /// Quizy sprawdzające materiał wg <see cref="ContentUsage"/>; gdy żadnego nie ma — także żywe kursy, w których materiał
    /// jest lekcją (osobne polecenie).
    /// </summary>
    Task<ContentUsage> FindUsageAsync(ContentId id, CancellationToken ct);
}
