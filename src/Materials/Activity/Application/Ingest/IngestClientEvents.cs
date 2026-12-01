using Materials.Shared.Domain;
using MediatR;

namespace Materials.Activity.Application.Ingest;

/// <summary>
/// Partia zdarzeń klienta zalogowanego użytkownika (<paramref name="UserId"/> z <c>sub</c>) w experience z tokenu.
/// Jedyna droga zapisu Aktywności, także online (partia z jednym zdarzeniem).
/// </summary>
public sealed record IngestClientEvents(string UserId, string Experience, IReadOnlyList<ClientEvent> Events)
    : IRequest<Result<IReadOnlyList<ClientEventResult>>>
{
    public const int MaxEvents = 200;
    public const string InvalidBatch = "invalid_batch";
    public const string RetryLater = "retry_later";
}

internal sealed class IngestClientEventsHandler(ClientEventProcessor processor)
    : IRequestHandler<IngestClientEvents, Result<IReadOnlyList<ClientEventResult>>>
{
    public async Task<Result<IReadOnlyList<ClientEventResult>>> Handle(IngestClientEvents request, CancellationToken ct)
    {
        if (request.Events.Count > IngestClientEvents.MaxEvents)
        {
            return Failure.BadRequest(IngestClientEvents.InvalidBatch,
                $"Partia może zawierać najwyżej {IngestClientEvents.MaxEvents} zdarzeń.");
        }

        try
        {
            return Result<IReadOnlyList<ClientEventResult>>.Success(
                await processor.ProcessAsync(request.UserId, request.Experience, request.Events, ct));
        }
        catch (ClientEventRetriesExhaustedException)
        {
            // Zdarzenia zatwierdzone wcześniej zostają; ponowiona partia dostanie dla nich duplicate.
            return Failure.Unavailable(IngestClientEvents.RetryLater, "Zapis koliduje z równoległym żądaniem. Ponów partię.");
        }
    }
}
