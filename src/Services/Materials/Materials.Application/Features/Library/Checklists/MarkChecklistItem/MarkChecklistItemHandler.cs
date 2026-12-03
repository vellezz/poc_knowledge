using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Checklists;
using MediatR;

namespace Materials.Application.Features.Library.Checklists.MarkChecklistItem;

internal sealed class MarkChecklistItemHandler(
    IChecklistStateRepository checklists, ICatalogFacts catalog, ICurrentUser user)
    : IRequestHandler<MarkChecklistItemCommand, Result>
{
    public async Task<Result> Handle(MarkChecklistItemCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        var version = await catalog.GetVersionAsync(command.VersionId, cancellationToken);
        if (version is null) return LibraryErrors.UnknownContent;
        if (version.Admits(command.ContentId, command.Experience).TryGetFailure(out var refused)) return refused;
        var checklist = await catalog.GetChecklistItemsAsync(command.VersionId, cancellationToken);
        var item = new ChecklistItemRef(command.BlockId, command.ItemId);
        var state = await checklists.FindAsync(userId, command.ContentId, item.BlockId, item.ItemId, cancellationToken);
        if (state is not null) return state.MarkAgain(checklist, command.Done, command.OccurredAt);
        if (!ChecklistState.Mark(userId, command.ContentId, checklist, item, command.Done, command.OccurredAt).TryGetValue(out var marked, out var invalid)) return invalid;
        checklists.Add(marked);
        return Result.Success();
    }
}
