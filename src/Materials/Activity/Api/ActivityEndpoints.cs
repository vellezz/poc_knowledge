using Materials.Activity.Application.Features.Ingest;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;

namespace Materials.Activity.Api;

/// <summary>
/// Aktywność użytkownika (przez BFF experience): <c>POST /v1/me/events</c> przyjmuje partię zdarzeń z kolejki
/// telefonu i zwraca wynik każdego zdarzenia. Token czytelnika z <c>sub</c> (<see cref="ActivityUser"/>).
/// </summary>
public static class ActivityEndpoints
{
    /// <summary>Limit ciała żądania partii (200 zdarzeń mieści się z dużym zapasem).</summary>
    public const long MaxBodyBytes = 1024 * 1024;

    public sealed record EventsBody(IReadOnlyList<EventBody?>? Events);

    /// <summary>Zdarzenie w postaci z sieci: pola wymagane są tu opcjonalne, żeby brak dało się odróżnić od wartości domyślnej.</summary>
    public sealed record EventBody(
        Guid? ClientEventId, string? Type, DateTimeOffset? OccurredAt,
        Guid? ContentId, Guid? VersionId, int? ProgressPercent, int? Position, int? TimeSpentSecDelta,
        string? BlockId, string? ItemId, bool? Done, int? Rating,
        Guid? CourseId, Guid? CourseVersionId, Guid? LessonId);

    public sealed record EventsResponse(IReadOnlyList<ClientEventResult> Results);

    public static IEndpointRouteBuilder MapActivityEndpoints(this IEndpointRouteBuilder app)
    {
        var me = app.MapGroup("/v1/me").RequireAuthorization(Policies.Reader).AddEndpointFilter(ActivityUser.Filter);

        me.MapPost("/events", async (EventsBody? body, HttpContext http, ISender sender, CancellationToken ct) =>
        {
            if (ToEvents(body) is not { } events)
            {
                return ApiProblems.Problem(StatusCodes.Status400BadRequest, IngestClientEvents.InvalidBatch,
                    "Partia musi mieć listę events, a każde zdarzenie: clientEventId, type i occurredAt.");
            }

            var user = ActivityUser.Of(http);
            return (await sender.Send(new IngestClientEvents(user.UserId, user.Experience, events), ct))
                .ToHttp(results => ReaderResponses.Ok(new EventsResponse(results)));
        }).WithBodySizeLimit(MaxBodyBytes);

        return app;
    }

    /// <summary>Zdarzenia partii albo <c>null</c>, gdy partia jest źle zbudowana (brak listy albo pól wymaganych).</summary>
    private static List<ClientEvent>? ToEvents(EventsBody? body)
    {
        if (body?.Events is not { } items)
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
