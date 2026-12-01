using Materials.Catalog.Application.Reading;

namespace Materials.Catalog.Application.Availability;

/// <summary>
/// Wersje dostępne dla innych kontekstów (np. zdarzeń Aktywności wysłanych offline): wersja nieusuniętego materiału (kursu)
/// w stanie <c>published</c> albo <c>withdrawn</c> z niepustym <c>PublishedAt</c> — czyli opublikowana teraz albo kiedyś.
/// </summary>
public interface IAvailableVersions
{
    /// <summary>Dostępne wersje materiałów spośród podanych (jedno zapytanie, bez treści wersji); niedostępnych nie ma w wyniku.</summary>
    Task<IReadOnlyList<AvailableContentVersion>> ContentVersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct);

    /// <summary>
    /// Pozycje bloków <c>checklist</c> z treści dostępnej wersji (także zagnieżdżonych); pusta lista, gdy wersja niedostępna albo
    /// treść nieczytelna.
    /// </summary>
    Task<IReadOnlyList<AvailableChecklistItem>> ChecklistItemsAsync(Guid versionId, CancellationToken ct);

    /// <summary>Experience wszystkich dostępnych wersji materiału (bez powtórzeń); <c>null</c>, gdy materiał nie ma dostępnej wersji.</summary>
    Task<IReadOnlyList<string>?> ContentExperiencesAsync(Guid contentId, CancellationToken ct);

    /// <summary>Dostępne wersje kursów spośród podanych, z lekcjami w kolejności modułów i lekcji; niedostępnych nie ma w wyniku.</summary>
    Task<IReadOnlyList<AvailableCourseVersion>> CourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct);
}
