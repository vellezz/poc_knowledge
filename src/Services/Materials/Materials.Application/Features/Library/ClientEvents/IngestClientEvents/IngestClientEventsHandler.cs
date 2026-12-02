using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.RequestCodes;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using MediatR;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

/// <summary>
/// Najpierw użytkownik żądania (401) i experience ze słownika (400), potem partia. Stosuje partię zdarzeń po jednym:
/// zdarzenia w kolejności <c>OccurredAt</c> (przy równych czasach — kolejność żądania), wyniki w kolejności żądania. Każde zdarzenie to komenda swojego typu z własną transakcją; zdarzenie zastosowane wcześniej
/// (znacznik w <see cref="IProcessedClientEventRepository"/>) jest <c>duplicate</c> bez wysyłania komendy. Zdarzenie, które
/// przegrało współbieżność przy każdej próbie, przerywa partię (503 <c>retry_later</c>).
/// </summary>
internal sealed class IngestClientEventsHandler(
    ISender sender, IProcessedClientEventRepository processed, ICatalogFacts catalog, ICurrentUser user, IClock clock)
    : IRequestHandler<IngestClientEvents, Result<IReadOnlyList<ClientEventResult>>>
{
    public async Task<Result<IReadOnlyList<ClientEventResult>>> Handle(IngestClientEvents request, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (request.Experience is not { } experience || !await catalog.ExperienceExistsAsync(experience, cancellationToken)) return RequestCodeErrors.InvalidExperience(request.Experience);
        if (request.Events is not { } events) return ClientEventBatchErrors.Malformed;
        if (events.Count > IngestClientEvents.MaxEvents) return ClientEventBatchErrors.TooLarge;
        var alreadyApplied = await processed.AlreadyProcessedAsync(userId, [.. events.Select(e => e.ClientEventId).Distinct()], cancellationToken);
        var results = new ClientEventResult[events.Count];
        foreach (var (e, index, occurredAt) in InOccurrenceOrder(events, clock.UtcNow))
        {
            var result = alreadyApplied.Contains(e.ClientEventId)
                ? ClientEventResult.Duplicate(e.ClientEventId)
                : await ApplyAsync(e, experience, occurredAt, cancellationToken);
            if (result is null) return ClientEventBatchErrors.RetryLater;
            results[index] = result;
        }

        return results;
    }

    private static IEnumerable<(ClientEvent Event, int Index, DateTimeOffset OccurredAt)> InOccurrenceOrder(IReadOnlyList<ClientEvent> events, DateTimeOffset now)
        => events.Select((e, index) => (Event: e, Index: index, OccurredAt: ClientTime.Clamp(e.OccurredAt, now)))
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.Index);

    /// <returns>Wynik zdarzenia albo <c>null</c>, gdy przegrało współbieżność przy każdej próbie.</returns>
    private async Task<ClientEventResult?> ApplyAsync(ClientEvent e, ExperienceCode experience, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        if (!ClientEventCommands.IsKnownType(e.Type)) return ClientEventResult.Ignored(e.ClientEventId, ClientEventResult.UnknownType);
        if (ClientEventCommands.From(e, experience, occurredAt) is not { } command) return ClientEventResult.Ignored(e.ClientEventId, ClientEventResult.InvalidValue);
        var outcome = await sender.Send(command, cancellationToken);
        if (!outcome.TryGetFailure(out var failure)) return ClientEventResult.Applied(e.ClientEventId);
        return failure.Code == PersistenceConflicts.ConcurrencyConflictCode ? null : ClientEventResult.Refused(e.ClientEventId, failure);
    }
}
