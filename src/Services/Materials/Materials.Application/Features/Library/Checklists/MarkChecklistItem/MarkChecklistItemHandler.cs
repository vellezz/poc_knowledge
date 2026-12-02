using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.ClientEvents;

namespace Materials.Application.Features.Library.Checklists.MarkChecklistItem;

/// <summary>
/// Sprawdza wersję i jej listy do odhaczania w Katalogu i woła <see cref="ChecklistState.MarkAgain"/> albo zapisuje pierwszy stan
/// pozycji (<see cref="ChecklistState.Mark"/>). Razem ze skutkiem zapisuje znacznik zdarzenia (<see cref="ProcessedClientEvent"/>).
/// </summary>
internal sealed class MarkChecklistItemHandler(
    IProcessedClientEventRepository processed, IChecklistStateRepository checklists, ICatalogFacts catalog, ICurrentUser user, IClock clock)
    : ICommandHandler<MarkChecklistItem>
{
    public async Task<Result> Handle(MarkChecklistItem command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var version = await catalog.GetVersionAsync(command.VersionId, cancellationToken);
        if (version is null) return LibraryErrors.UnknownContent;
        if (version.ContentId != command.ContentId) return LibraryErrors.VersionOfAnotherContent;
        if (!version.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        var items = await catalog.GetChecklistItemsAsync(command.VersionId, cancellationToken);
        if (!items.Contains(new ChecklistItemRef(command.BlockId, command.ItemId))) return ChecklistStateErrors.UnknownItem;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        var state = await checklists.FindAsync(userId, command.ContentId, command.BlockId, command.ItemId, cancellationToken);
        if (state is not null) return state.MarkAgain(command.Done, command.OccurredAt);
        checklists.Add(ChecklistState.Mark(userId, command.ContentId, command.BlockId, command.ItemId, command.Done, command.OccurredAt));
        return Result.Success();
    }
}
