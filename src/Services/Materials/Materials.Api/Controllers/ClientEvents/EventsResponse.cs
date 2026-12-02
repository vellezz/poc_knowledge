using Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

namespace Materials.Api.Controllers.ClientEvents;

/// <summary>Wynik partii: wynik każdego zdarzenia w kolejności partii.</summary>
/// <param name="Results">Wyniki zdarzeń.</param>
public sealed record EventsResponse(IReadOnlyList<ClientEventResult> Results);
