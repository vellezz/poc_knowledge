using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.ClientEvents;

/// <summary>Znaczniki zastosowanych zdarzeń; o duplikacie rozstrzyga indeks unikalny (użytkownik, <c>clientEventId</c>).</summary>
public interface IProcessedClientEventRepository
{
    /// <summary>Które z podanych zdarzeń użytkownika mają już znacznik (szybka ścieżka powtórki; o wyścigu rozstrzyga <see cref="TryMarkAsync"/>).</summary>
    Task<IReadOnlySet<Guid>> AlreadyProcessedAsync(UserId userId, IReadOnlyCollection<Guid> clientEventIds, CancellationToken ct);

    /// <summary>
    /// Zapisuje znacznik od razu (pierwsze polecenie transakcji zdarzenia); <c>false</c>, gdy zdarzenie ma już znacznik —
    /// także zatwierdzony przez równoległe żądanie, na którego niezatwierdzony wiersz zapis czekał.
    /// </summary>
    Task<bool> TryMarkAsync(ProcessedClientEvent marker, CancellationToken ct);
}
