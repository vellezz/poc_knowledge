namespace Materials.Api.Requests;

/// <summary>Ciało <c>POST /v1/me/events</c>: partia zdarzeń z kolejki telefonu.</summary>
/// <param name="Events">Zdarzenia w kolejności z kolejki klienta.</param>
public sealed record EventsRequest(IReadOnlyList<EventRequest?>? Events);
