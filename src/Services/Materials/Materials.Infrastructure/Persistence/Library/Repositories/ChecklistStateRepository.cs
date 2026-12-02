using Materials.Domain.Library.Checklists;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Library.Repositories;

internal sealed class ChecklistStateRepository(ActivityWriteDbContext db) : IChecklistStateRepository
{
    public Task<bool> ApplyLatestAsync(ChecklistState state, CancellationToken ct)
    {
        db.Enlist(state);
        var userId = state.UserId;
        var contentId = state.ContentId;
        var blockId = state.BlockId;
        var itemId = state.ItemId;
        var done = state.Done;
        var at = state.At;
        var row = db.ChecklistStates.Where(b => b.UserId == userId && b.ContentId == contentId && b.BlockId == blockId && b.ItemId == itemId);

        return LatestWinsWrite.ApplyAsync(
            () => row.Where(b => b.At <= at).ExecuteUpdateAsync(s => s.SetProperty(b => b.Done, done).SetProperty(b => b.At, at), ct),
            () => row.AnyAsync(ct),
            () => db.ChecklistStates.Add(state));
    }
}
