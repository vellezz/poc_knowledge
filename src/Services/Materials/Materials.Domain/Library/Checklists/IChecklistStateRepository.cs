using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Checklists;

public interface IChecklistStateRepository
{
    /// <summary>Stan pozycji listy w materiale albo <c>null</c>.</summary>
    Task<ChecklistState?> FindAsync(UserId userId, Guid contentId, string blockId, string itemId, CancellationToken ct);

    void Add(ChecklistState state);
}
