using Materials.Domain.Library.Progress;

namespace Materials.Infrastructure.Persistence.Write.Records;

/// <summary>
/// Postęp użytkownika w materiale (wspólny dla języków). Zapis „tylko wyższa wartość”: procent i pozycja biorą
/// maksimum, czas się sumuje, znaczniki czasu nie cofają się — bezpieczny przy powtórkach i zdarzeniach spóźnionych.
/// Wiersz utrzymują wyłącznie operacje zbiorowe repozytorium postępu (reguła w domenie).
/// </summary>
internal sealed class UserContentState
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }

    /// <summary>Wersja z najpóźniejszego (wg czasu klienta) zastosowanego zdarzenia.</summary>
    public Guid LastVersionId { get; set; }

    public int ProgressPercent { get; set; }
    public int MaxPosition { get; set; }
    public long TimeSpentSec { get; set; }
    public UserContentStatus Status { get; set; }
    public DateTimeOffset FirstOpenedAt { get; set; }
    public DateTimeOffset LastActivityAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>Najpóźniejszy czas klienta (<c>OccurredAt</c>) spośród zastosowanych zdarzeń.</summary>
    public DateTimeOffset ClientUpdatedAt { get; set; }
}
