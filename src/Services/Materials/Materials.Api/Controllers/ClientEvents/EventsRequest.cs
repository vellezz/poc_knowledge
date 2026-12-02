using Materials.Api.Http;
using Materials.Application.Features.Library.ClientEvents.IngestClientEvents;
using Materials.Domain.BuildingBlocks;

namespace Materials.Api.Controllers.ClientEvents;

/// <summary>Ciało <c>POST /v1/me/events</c>: partia zdarzeń z kolejki telefonu.</summary>
/// <param name="Events">Zdarzenia w kolejności z kolejki klienta.</param>
public sealed record EventsRequest([property: ContractRequired] IReadOnlyList<EventRequest?>? Events)
{
    /// <summary>Partia użytkownika żądania; brak ciała albo źle zbudowana partia to partia bez zdarzeń (400).</summary>
    public static IngestClientEvents ToCommand(EventsRequest? body, string? experience)
        => new(RequestCodes.Experience(experience), body?.ToClientEvents());

    /// <summary>Zdarzenia partii albo <c>null</c>, gdy partia jest źle zbudowana (brak listy albo pól wymaganych).</summary>
    public IReadOnlyList<ClientEvent>? ToClientEvents()
    {
        if (Events is not { } items)
            return null;

        var events = new List<ClientEvent>(items.Count);
        foreach (var item in items)
        {
            if (item is not { ClientEventId: { } id, Type: { Length: > 0 } type, OccurredAt: { } occurredAt } || id == Guid.Empty)
                return null;

            events.Add(new ClientEvent(id, type, occurredAt,
                item.ContentId, item.VersionId, item.ProgressPercent, item.Position, item.TimeSpentSecDelta,
                item.BlockId, item.ItemId, item.Done, item.Rating,
                item.CourseId, item.CourseVersionId, item.LessonId));
        }

        return events;
    }
}
