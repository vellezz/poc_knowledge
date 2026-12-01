namespace Materials.Activity.Domain.Common;

/// <summary>
/// Reguła stanów „wygrywa najpóźniejszy czas klienta” (stan pozycji listy, ocena): zdarzenie zmienia zapisany stan, gdy
/// zapisany czas nie jest późniejszy od czasu zdarzenia (przy równych czasach wygrywa zdarzenie zastosowane później).
/// Starsze zdarzenie jest zastosowane, ale niczego nie zmienia.
/// </summary>
public static class LatestWins
{
    public static bool Overrides(DateTimeOffset storedAt, DateTimeOffset eventAt) => storedAt <= eventAt;
}
