using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Workflow;

namespace Materials.Catalog.Domain.Contents;

/// <summary>Materiały: operacje wspólne z kursami (<see cref="IEditorialParentRepository{TParent, TParentId}"/>) i użycia materiału.</summary>
public interface IContentRepository : IEditorialParentRepository<Content, ContentId>
{
    /// <summary>Żywy materiał do zmiany (usunięty to <c>null</c>); zmiany zapisze jednostka pracy.</summary>
    Task<Content?> GetAsync(ContentId id, CancellationToken ct);

    /// <summary>
    /// Wiąże bieżący zapis jednostki pracy z niezmienionym materiałem: zapis nie powiedzie się, jeśli materiał zmienił się od
    /// odczytu (np. został usunięty), a dla równoległych operacji sam liczy się jako zmiana materiału. Dla operacji na innym
    /// agregacie, która jest poprawna tylko przy żywym materiale (publikacja wersji).
    /// </summary>
    void RequireUnchangedOnSave(Content content);

    /// <summary>
    /// Quizy sprawdzające materiał wg <see cref="ContentUsage"/>; gdy żadnego nie ma — także żywe kursy, w których materiał
    /// jest lekcją (osobne polecenie).
    /// </summary>
    Task<ContentUsage> FindUsageAsync(ContentId id, CancellationToken ct);
}
