using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using Materials.Infrastructure.Persistence.Library.Configurations;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Library.Repositories;

internal sealed class ProcessedClientEventRepository(ActivityWriteDbContext db) : IProcessedClientEventRepository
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

    public async Task<bool> TryMarkAsync(ProcessedClientEvent marker, CancellationToken ct)
    {
        db.ProcessedClientEvents.Add(marker);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception, ProcessedClientEventConfiguration.UniqueIndex))
        {
            return false;
        }
    }
}
