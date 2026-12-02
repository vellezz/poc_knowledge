using Materials.Application.Editorial;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Common;

internal static class WorkflowLogReader
{
    public static async Task<IReadOnlyList<WorkflowLogItem>> ReadAsync(
        MaterialsDbContext db, Guid versionId, SubjectKind kind, CancellationToken ct)
    {
        var rows = await db.WorkflowLogs.AsNoTracking()
            .Where(l => l.VersionId == versionId && l.SubjectKind == kind)
            .OrderBy(l => l.At).ThenBy(l => l.Id)
            .Select(l => new { l.FromState, l.ToState, l.UserId, l.At, l.Comment })
            .ToListAsync(ct);
        return [.. rows.Select(l => new WorkflowLogItem(
            l.FromState is { } from ? EnumText.ToText(from) : null, EnumText.ToText(l.ToState), l.UserId, l.At, l.Comment))];
    }
}
