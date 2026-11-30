using Materials.Shared.Results;
using MediatR;

namespace Materials.Activity.Ingest;

/// <summary>
/// Partia zdarzeń klienta zalogowanego użytkownika (<paramref name="UserId"/> z <c>sub</c>) w experience z tokenu.
/// Jedyna droga zapisu Aktywności, także online (partia z jednym zdarzeniem).
/// </summary>
public sealed record IngestClientEvents(string UserId, string Experience, IReadOnlyList<ClientEvent> Events)
    : IRequest<Result<IReadOnlyList<ClientEventResult>>>
{
    public const int MaxEvents = 200;
    public const string InvalidBatch = "invalid_batch";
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

        return Result<IReadOnlyList<ClientEventResult>>.Success(
            await processor.ProcessAsync(request.UserId, request.Experience, request.Events, ct));
    }
}
