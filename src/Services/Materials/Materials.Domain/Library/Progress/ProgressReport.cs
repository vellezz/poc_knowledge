namespace Materials.Domain.Library.Progress;

/// <summary>
/// Wartości zgłoszone w jednym zdarzeniu postępu: czas klienta (<see cref="At"/>, przycięty do czasu serwera), czas serwera
/// przyjęcia (<see cref="ReceivedAt"/>) i — każde opcjonalne — procent (0–<see cref="ContentProgress.MaxPercent"/>), pozycja
/// w języku wersji (≥ 0) i przyrost czasu czytania w sekundach (0–<see cref="ContentProgress.MaxSecondsPerReport"/>). Zakresy
/// sprawdza walidator komendy; brak wartości nie zmienia stanu.
/// </summary>
public sealed record ProgressReport(DateTimeOffset At, DateTimeOffset ReceivedAt, int? Percent, int? Position, int? TimeSpentSeconds)
{
    /// <summary>Samo otwarcie materiału: bez wartości.</summary>
    public static ProgressReport Opening(DateTimeOffset at, DateTimeOffset receivedAt) => new(at, receivedAt, null, null, null);
}
