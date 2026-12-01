using Materials.Activity.Domain.CatalogView;

namespace Materials.Activity.Domain.Progress;

/// <summary>
/// Wkład jednego zdarzenia w postęp użytkownika w materiale: wersja (i jej język), czas klienta oraz — opcjonalnie —
/// procent, pozycja w języku wersji i przyrost czasu. Brak wartości nie zmienia stanu.
/// </summary>
public sealed record ProgressEntry(VersionFacts Version, DateTimeOffset At, ProgressPercent? Percent, Position? Position, TimeSpentDelta? TimeSpent)
{
    /// <summary>Procent do porównania z zapisanym maksimum (brak to 0, czyli bez zmiany).</summary>
    public int PercentOrZero => Percent?.Value ?? 0;

    /// <summary>Przyrost czasu do dodania (brak to 0).</summary>
    public long SecondsOrZero => TimeSpent?.Seconds ?? 0;
}
