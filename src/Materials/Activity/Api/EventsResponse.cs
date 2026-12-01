using Materials.Activity.Application.Features.Ingest;

namespace Materials.Activity.Api;

/// <summary>Wynik partii: wynik każdego zdarzenia w kolejności partii.</summary>
/// <param name="Results">Wyniki zdarzeń.</param>
public sealed record EventsResponse(IReadOnlyList<ClientEventResult> Results);
