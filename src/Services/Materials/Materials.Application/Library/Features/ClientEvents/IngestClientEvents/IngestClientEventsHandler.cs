using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using MediatR;

namespace Materials.Application.Library.Features.ClientEvents.IngestClientEvents;

/// <summary>
/// Stosuje partię zdarzeń po jednym: zdarzenia w kolejności <c>OccurredAt</c> (przy równych czasach — kolejność żądania),
/// wyniki w kolejności żądania. Każde zdarzenie to komenda swojego typu z własną transakcją; zdarzenie zastosowane wcześniej
/// (znacznik w <see cref="IProcessedClientEventRepository"/>) jest <c>duplicate</c> bez wysyłania komendy. Zdarzenie, które
/// przegrało współbieżność przy każdej próbie, przerywa partię (503 <c>retry_later</c>).
/// </summary>
internal sealed class IngestClientEventsHandler(
    ISender sender, IProcessedClientEventRepository processed, IUnitOfWork unitOfWork, ICurrentUser user, IClock clock)
    : IRequestHandler<IngestClientEvents, Result<IReadOnlyList<ClientEventResult>>>
{
    public async Task<Result<IReadOnlyList<ClientEventResult>>> Handle(IngestClientEvents request, CancellationToken cancellationToken)
    {
        if (request.Events is not { } events) return ClientEventBatchErrors.Malformed;
        if (events.Count > IngestClientEvents.MaxEvents) return ClientEventBatchErrors.TooLarge;
        var alreadyApplied = await processed.AlreadyProcessedAsync(user.LibraryUserId(), [.. events.Select(e => e.ClientEventId).Distinct()], cancellationToken);
        var results = new ClientEventResult[events.Count];
        foreach (var (e, index, occurredAt) in InOccurrenceOrder(events, clock.UtcNow))
        {
            var result = alreadyApplied.Contains(e.ClientEventId)
                ? ClientEventResult.Duplicate(e.ClientEventId)
                : await ApplyAsync(e, request.Experience, occurredAt, cancellationToken);
            if (result is null) return ClientEventBatchErrors.RetryLater;
            results[index] = result;
        }

        return results;
    }

    private static IEnumerable<(ClientEvent Event, int Index, DateTimeOffset OccurredAt)> InOccurrenceOrder(IReadOnlyList<ClientEvent> events, DateTimeOffset now)
        => events.Select((e, index) => (Event: e, Index: index, OccurredAt: ClientTime.Clamp(e.OccurredAt, now)))
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.Index);

    /// <returns>Wynik zdarzenia albo <c>null</c>, gdy przegrało współbieżność przy każdej próbie.</returns>
    private async Task<ClientEventResult?> ApplyAsync(ClientEvent e, string experience, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        if (!ClientEventCommands.IsKnownType(e.Type)) return ClientEventResult.Ignored(e.ClientEventId, ClientEventResult.UnknownType);
        if (ClientEventCommands.From(e, experience, occurredAt) is not { } command) return ClientEventResult.Ignored(e.ClientEventId, ClientEventResult.InvalidValue);

        // Jeden kontekst zapisu obsługuje całą partię: każde zdarzenie czyta agregaty od nowa, nie ze stanu poprzedniego zdarzenia.
        unitOfWork.DiscardChanges();
        var outcome = await sender.Send(command, cancellationToken);
        if (!outcome.TryGetFailure(out var failure)) return ClientEventResult.Applied(e.ClientEventId);
        return failure.Code == PersistenceConflicts.ConcurrencyConflictCode ? null : ClientEventResult.Refused(e.ClientEventId, failure);
    }
}
