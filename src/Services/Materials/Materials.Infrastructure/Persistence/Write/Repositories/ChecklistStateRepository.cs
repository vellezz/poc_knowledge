using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.Common;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class ChecklistStateRepository(MaterialsWriteDbContext db) : IChecklistStateRepository
{
    public Task<ChecklistState?> FindAsync(UserId userId, Guid contentId, string blockId, string itemId, CancellationToken ct)
        => db.ChecklistStates.SingleOrDefaultAsync(
            s => s.UserId == userId && s.ContentId == contentId && s.BlockId == blockId && s.ItemId == itemId, ct);

    public void Add(ChecklistState state) => db.ChecklistStates.Add(state);
}
