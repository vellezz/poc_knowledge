using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library;

/// <summary>
/// Porażki wspólne dla zdarzeń biblioteki, które sprawdzają materiał w Katalogu. Kod porażki jest powodem pominięcia
/// zdarzenia klienta (<c>ignored</c> z <c>reason</c>): zdarzenie nie ma skutku i nie zostaje zapisane.
/// </summary>
public static class LibraryErrors
{
    /// <summary>Wersja (albo materiał) nie istnieje, nigdy nie była opublikowana albo materiał usunięto.</summary>
    public static readonly Failure UnknownContent =
        Failure.Conflict("unknown_content", "Materiał albo wersja nie istnieje, nie była opublikowana albo została usunięta.");

    /// <summary>Materiał (kurs) nie jest przypisany do experience czytelnika.</summary>
    public static readonly Failure NotInExperience =
        Failure.Conflict("not_in_experience", "Materiał nie jest dostępny w experience czytelnika.");

    /// <summary>Wskazana wersja należy do innego materiału niż wskazany w zdarzeniu.</summary>
    public static readonly Failure VersionOfAnotherContent =
        Failure.Conflict("invalid_value", "Wersja nie należy do wskazanego materiału.");
}
