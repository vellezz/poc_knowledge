using Materials.Domain.Library.CatalogView;

namespace Materials.Application.Features.Library.Ports;

/// <summary>
/// Fakty o materiałach i kursach, o które pytają przypadki użycia biblioteki (zdarzenia klienta, ukończenie); implementuje
/// zapytanie na modelu odczytu serwisu. „Dostępna” wersja to wersja nieusuniętego materiału (kursu), która jest albo była opublikowana — telefon może
/// wysłać zdarzenia offline do wersji zastąpionej w międzyczasie nowszą.
/// </summary>
public interface ICatalogFacts
{
    /// <summary>Fakty wersji materiału; <c>null</c>: nie istnieje, nigdy nie była opublikowana albo materiał usunięto.</summary>
    Task<VersionFacts?> GetVersionAsync(Guid versionId, CancellationToken ct);

    /// <summary>
    /// Fakty wielu wersji naraz (ta sama reguła dostępności co <see cref="GetVersionAsync"/>); niedostępnych wersji nie ma
    /// w wyniku. Jedno zapytanie — np. dla wszystkich rozpoczętych materiałów użytkownika po zaliczeniu quizu.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, VersionFacts>> GetVersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct);

    /// <summary>
    /// Pozycje bloków <c>checklist</c> z treści wersji dostępnej jak w <see cref="GetVersionAsync"/> (osobno, bo wymagają odczytu całej treści); pusta lista,
    /// gdy wersja niedostępna albo treść nieczytelna.
    /// </summary>
    Task<IReadOnlyList<ChecklistItemRef>> GetChecklistItemsAsync(Guid versionId, CancellationToken ct);

    /// <summary>
    /// Fakty materiału na poziomie całości (ulubione, ocena): experience wszystkich jego wersji, które są albo były
    /// opublikowane; <c>null</c>, gdy materiał nie istnieje, jest usunięty albo nie ma takiej wersji.
    /// </summary>
    Task<ContentFacts?> GetContentAsync(Guid contentId, CancellationToken ct);

    /// <summary>Fakty wersji kursu (ta sama reguła dostępności co dla materiału); <c>null</c>, gdy niedostępna.</summary>
    Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct);

    /// <summary>
    /// Fakty wielu wersji kursów naraz (ta sama reguła dostępności); niedostępnych nie ma w wyniku. Jedno wywołanie —
    /// np. dla wszystkich otwartych zapisów użytkownika po ukończeniu materiału.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, CourseFacts>> GetCourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct);

    /// <summary>Czy kod (w formacie kodu słownika) jest w słowniku experience; brak albo zły format to <c>false</c>.</summary>
    Task<bool> ExperienceExistsAsync(string? code, CancellationToken ct);
}
