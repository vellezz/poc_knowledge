using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Common;

/// <summary>
/// Czas serwera bazy (<c>SYSUTCDATETIME()</c>). Jedno źródło czasu dla znaczników, które porównuje synchronizacja
/// czytelnika (<c>PublishedAt</c>, <c>WorkflowLog.At</c>, <c>UpdatedAt</c> usuniętego materiału) i dla jej tokenu:
/// zegary instancji aplikacji i serwera bazy mogą się rozjeżdżać, a porównanie czasów z dwóch zegarów gubi zmiany.
/// </summary>
internal static class DatabaseClock
{
    public static async Task<DateTimeOffset> UtcNowAsync(CatalogDbContext db, CancellationToken ct)
    {
        var now = await db.Database.SqlQueryRaw<DateTime>("SELECT SYSUTCDATETIME() AS [Value]").SingleAsync(ct);
        return new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc));
    }
}
