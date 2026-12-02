using Materials.Application.Editorial;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Common;

/// <summary>Wiersze dziennika obiegu wersji materiału albo kursu — wspólna projekcja obu dzienników.</summary>
internal static class WorkflowLogReader
{
    /// <summary>Wiersze dziennika od najstarszego; remis czasu rozstrzyga <c>Id</c> (kolejność tworzenia).</summary>
    public static async Task<IReadOnlyList<WorkflowLogItem>> ReadAsync(
        MaterialsReadDbContext db, Guid versionId, SubjectKind kind, CancellationToken ct)
    {
        var rows = await db.WorkflowLogs.AsNoTracking()
            .Where(l => l.VersionId == versionId && l.SubjectKind == kind)
            .OrderBy(l => l.At).ThenBy(l => l.Id).ToListAsync(ct);
        return [.. rows.Select(l => new WorkflowLogItem(
            l.FromState is { } from ? EnumText.ToText(from) : null, EnumText.ToText(l.ToState), l.UserId, l.At, l.Comment))];
    }
}
