using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Library.Features.Ingest;

internal sealed class IngestClientEventsHandler(ClientEventProcessor processor)
    : IRequestHandler<IngestClientEvents, Result<IReadOnlyList<ClientEventResult>>>
{
    public async Task<Result<IReadOnlyList<ClientEventResult>>> Handle(IngestClientEvents request, CancellationToken ct)
    {
        if (request.Events is not { } events)
        {
            return Failure.BadRequest(IngestClientEvents.InvalidBatch,
                "Partia musi mieć listę events, a każde zdarzenie: clientEventId, type i occurredAt.");
        }

        if (events.Count > IngestClientEvents.MaxEvents)
        {
            return Failure.BadRequest(IngestClientEvents.InvalidBatch,
                $"Partia może zawierać najwyżej {IngestClientEvents.MaxEvents} zdarzeń.");
        }

        try
        {
            return Result<IReadOnlyList<ClientEventResult>>.Success(
                await processor.ProcessAsync(UserId.From(request.UserId), request.Experience, events, ct));
        }
        catch (ClientEventRetriesExhaustedException)
        {
            // Zdarzenia zatwierdzone wcześniej zostają; ponowiona partia dostanie dla nich duplicate.
            return Failure.Unavailable(IngestClientEvents.RetryLater, "Zapis koliduje z równoległym żądaniem. Ponów partię.");
        }
    }
}
