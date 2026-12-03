using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.RequestCodes;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using MediatR;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

internal sealed class IngestClientEventsHandler(
    ISender sender, IProcessedClientEventRepository processed, ICatalogFacts catalog, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<IngestClientEventsCommand, Result<IReadOnlyList<ClientEventResult>>>
{
    public async Task<Result<IReadOnlyList<ClientEventResult>>> Handle(IngestClientEventsCommand request, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (!ExperienceCode.Create(request.Experience, "experience").TryGetValue(out var experience, out var invalidExperience)) return RequestCodeErrors.InvalidExperience(invalidExperience);
        if (!await catalog.ExperienceExistsAsync(experience, cancellationToken)) return RequestCodeErrors.UnknownExperience(experience);
        if (request.Events is not { } events) return ClientEventBatchErrors.Malformed;
        if (events.Count > IngestClientEventsCommand.MaxEvents) return ClientEventBatchErrors.TooLarge;
        var alreadyApplied = await processed.AlreadyProcessedAsync(userId, [.. events.Select(e => e.ClientEventId).Distinct()], cancellationToken);
        var results = new ClientEventResult[events.Count];
        foreach (var (e, index, occurredAt) in InOccurrenceOrder(events, clock.GetUtcNow()))
        {
            if (alreadyApplied.Contains(e.ClientEventId))
            {
                results[index] = ClientEventResult.Duplicate(e.ClientEventId);
                continue;
            }

            if (!(await ApplyAsync(e, experience, occurredAt, cancellationToken)).TryGetValue(out var result, out var lostRace)) return lostRace;
            results[index] = result;
        }

        return results;
    }

    private static IEnumerable<(ClientEvent Event, int Index, DateTimeOffset OccurredAt)> InOccurrenceOrder(IReadOnlyList<ClientEvent> events, DateTimeOffset now)
        => events.Select((e, index) => (Event: e, Index: index, OccurredAt: ClientTime.Clamp(e.OccurredAt, now)))
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.Index);

    // Fails only when the event lost a race with a parallel request; then the whole batch is to be sent again.
    private async Task<Result<ClientEventResult>> ApplyAsync(ClientEvent e, ExperienceCode experience, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        if (!ClientEventCommands.IsKnownType(e.Type)) return ClientEventResult.Ignored(e.ClientEventId, ClientEventResult.UnknownType);
        if (ClientEventCommands.From(e, experience, occurredAt) is not { } command) return ClientEventResult.Ignored(e.ClientEventId, ClientEventResult.InvalidValue);
        var outcome = await sender.Send(command, cancellationToken);
        if (!outcome.TryGetFailure(out var failure)) return ClientEventResult.Applied(e.ClientEventId);
        if (failure == PersistenceConflicts.ConcurrencyConflict) return ClientEventBatchErrors.RetryLater;
        return ClientEventResult.Refused(e.ClientEventId, failure);
    }
}
