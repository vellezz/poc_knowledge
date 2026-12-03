using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.ClientEvents;
using MediatR;

namespace Materials.Application.Features.Library.Checklists.MarkChecklistItem;

internal sealed class MarkChecklistItemHandler(
    IProcessedClientEventRepository processed, IChecklistStateRepository checklists, ICatalogFacts catalog, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<MarkChecklistItemCommand, Result>
{
    public async Task<Result> Handle(MarkChecklistItemCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var version = await catalog.GetVersionAsync(command.VersionId, cancellationToken);
        if (version is null) return LibraryErrors.UnknownContent;
        if (version.ContentId != command.ContentId) return LibraryErrors.VersionOfAnotherContent;
        if (!version.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        var items = await catalog.GetChecklistItemsAsync(command.VersionId, cancellationToken);
        if (!items.Contains(new ChecklistItemRef(command.BlockId, command.ItemId))) return ChecklistStateErrors.UnknownItem;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.GetUtcNow()));
        var state = await checklists.FindAsync(userId, command.ContentId, command.BlockId, command.ItemId, cancellationToken);
        if (state is not null)
        {
            state.MarkAgain(command.Done, command.OccurredAt);
            return Result.Success();
        }

        checklists.Add(ChecklistState.Mark(userId, command.ContentId, command.BlockId, command.ItemId, command.Done, command.OccurredAt));
        return Result.Success();
    }
}
