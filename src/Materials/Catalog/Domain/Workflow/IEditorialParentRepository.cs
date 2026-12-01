using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Domain.Workflow;

/// <summary>
/// Rodzic wersji objętych obiegiem (materiał albo kurs). Operacje „zajmij” i „zablokuj” są atomowe i wykonują się w bieżącej
/// transakcji jednostki pracy; kolejność blokad w całym katalogu to rodzic, potem wersja.
/// </summary>
public interface IEditorialParentRepository<TParent, in TParentId>
    where TParent : class
    where TParentId : struct
{
    /// <summary>Rodzic nieusunięty; usunięty jest niewidoczny.</summary>
    Task<TParent?> FindAsync(TParentId id, CancellationToken ct);

    /// <summary>Czy rodzic istnieje i nie jest usunięty (osobne polecenie, bez złączenia z wersją).</summary>
    Task<bool> ExistsAsync(TParentId id, CancellationToken ct);

    /// <summary>Czy slug jest zajęty, także przez usuniętego rodzica.</summary>
    Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct);

    void Add(TParent parent);

    /// <summary>
    /// Dotyka żywego wiersza rodzica (<c>UpdatedAt</c>), biorąc go na wyłączność do końca transakcji — pierwszy krok zapisu
    /// szkicu i tworzenia wersji. <c>false</c>, gdy rodzic jest usunięty albo nie istnieje.
    /// </summary>
    Task<bool> TouchAsync(TParentId id, DateTimeOffset now, CancellationToken ct);

    /// <summary>
    /// Współdzielona blokada żywego wiersza rodzica do końca transakcji (przejścia obiegu): przejścia nie wykluczają się
    /// nawzajem, ale usunięcie czeka na trwające przejścia. <c>false</c>, gdy rodzic jest usunięty albo nie istnieje.
    /// </summary>
    Task<bool> LockSharedAsync(TParentId id, CancellationToken ct);

    /// <summary>
    /// Zajęcie do usunięcia na początku transakcji: oznacza rodzica jako usuniętego (z <c>UpdatedAt</c>), czeka na trwające
    /// przejścia, a późniejsze przejścia i zapisy widzą go jako usuniętego. Cofnięcie transakcji cofa zajęcie.
    /// </summary>
    Task<bool> TryClaimDeletionAsync(TParentId id, DateTimeOffset now, CancellationToken ct);
}
