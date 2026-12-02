using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.ClientEvents;

/// <summary>
/// Znaczniki zastosowanych zdarzeń klienta. O duplikacie rozstrzyga indeks unikalny (użytkownik, <c>clientEventId</c>):
/// dwa równoległe zapisy tego samego zdarzenia kończą się naruszeniem indeksu, a ponowione wykonanie widzi znacznik.
/// </summary>
public interface IProcessedClientEventRepository
{
    /// <summary>Które z podanych zdarzeń użytkownika mają już znacznik (cała partia jednym odczytem).</summary>
    Task<IReadOnlySet<Guid>> AlreadyProcessedAsync(UserId userId, IReadOnlyCollection<Guid> clientEventIds, CancellationToken ct);

    /// <summary>Czy zdarzenie użytkownika ma już znacznik (także zatwierdzony przez równoległe żądanie).</summary>
    Task<bool> ExistsAsync(UserId userId, Guid clientEventId, CancellationToken ct);

    void Add(ProcessedClientEvent marker);
}
