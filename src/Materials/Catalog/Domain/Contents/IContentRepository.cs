using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Domain.Contents;

/// <summary>
/// Materiały. Operacje „zajmij” i „zablokuj” są atomowe i wykonują się w bieżącej transakcji jednostki pracy; kolejność
/// blokad w całym katalogu to rodzic, potem wersja.
/// </summary>
public interface IContentRepository
{
    /// <summary>Materiał nieusunięty; usunięty jest niewidoczny.</summary>
    Task<Content?> FindAsync(ContentId id, CancellationToken ct);

    /// <summary>Czy materiał istnieje i nie jest usunięty (osobne polecenie, bez złączenia z wersją).</summary>
    Task<bool> ExistsAsync(ContentId id, CancellationToken ct);

    /// <summary>Czy slug jest zajęty, także przez materiał usunięty.</summary>
    Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct);

    void Add(Content content);

    /// <summary>
    /// Dotyka żywego wiersza materiału (<c>UpdatedAt</c>), biorąc go na wyłączność do końca transakcji — pierwszy krok
    /// zapisu szkicu i tworzenia wersji. <c>false</c>, gdy materiał jest usunięty albo nie istnieje.
    /// </summary>
    Task<bool> TouchAsync(ContentId id, DateTimeOffset now, CancellationToken ct);

    /// <summary>
    /// Współdzielona blokada żywego wiersza materiału do końca transakcji (przejścia obiegu): przejścia nie wykluczają
    /// się nawzajem, ale usunięcie czeka na trwające przejścia. <c>false</c>, gdy materiał jest usunięty albo nie istnieje.
    /// </summary>
    Task<bool> LockSharedAsync(ContentId id, CancellationToken ct);

    /// <summary>
    /// Zajęcie do usunięcia na początku transakcji: oznacza materiał jako usunięty (z <c>UpdatedAt</c>), czeka na trwające
    /// przejścia, a późniejsze przejścia i zapisy widzą go jako usunięty. Cofnięcie transakcji cofa zajęcie.
    /// </summary>
    Task<bool> TryClaimDeletionAsync(ContentId id, DateTimeOffset now, CancellationToken ct);
}
