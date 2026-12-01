using Materials.Activity.Domain.Common;
using DomainClientEvent = Materials.Activity.Domain.ClientEvents.ClientEvent;

namespace Materials.Activity.Application.Features.Ingest;

/// <param name="Event">Zdarzenie po sprawdzeniu wartości; jego czas to czas klienta w UTC, przycięty do czasu serwera.</param>
/// <param name="ReceivedAt">Czas serwera przyjęcia partii.</param>
internal sealed record IncomingEvent(UserId UserId, string Experience, DomainClientEvent Event, DateTimeOffset ReceivedAt);
