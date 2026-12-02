using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class ProcessedClientEventRepository(MaterialsWriteDbContext db) : IProcessedClientEventRepository
{
    public async Task<IReadOnlySet<Guid>> AlreadyProcessedAsync(UserId userId, IReadOnlyCollection<Guid> clientEventIds, CancellationToken ct)
    {
        if (clientEventIds.Count == 0)
            return new HashSet<Guid>();

        var ids = clientEventIds.ToList();
        var found = await db.ProcessedClientEvents.AsNoTracking()
            .Where(p => p.UserId == userId && ids.Contains(p.ClientEventId))
            .Select(p => p.ClientEventId)
            .ToListAsync(ct);
        return found.ToHashSet();
    }

    public Task<bool> ExistsAsync(UserId userId, Guid clientEventId, CancellationToken ct)
        => db.ProcessedClientEvents.AnyAsync(p => p.UserId == userId && p.ClientEventId == clientEventId, ct);

    public void Add(ProcessedClientEvent marker) => db.ProcessedClientEvents.Add(marker);
}
