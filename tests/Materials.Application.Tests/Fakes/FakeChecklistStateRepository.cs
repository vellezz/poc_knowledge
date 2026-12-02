using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.Common;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeChecklistStateRepository : IChecklistStateRepository
{
    public PendingList<ChecklistState> Store { get; } = new();

    public List<ChecklistState> Items => Store.Items;

    public Task<ChecklistState?> FindAsync(UserId userId, Guid contentId, string blockId, string itemId, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(s => s.UserId == userId && s.ContentId == contentId && s.BlockId == blockId && s.ItemId == itemId));

    public void Add(ChecklistState state) => Store.Add(state);
}
