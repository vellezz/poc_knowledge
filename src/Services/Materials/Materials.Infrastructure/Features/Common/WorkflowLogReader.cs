using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Workflow;
using Materials.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Common;

internal static class WorkflowLogReader
{
    public static async Task<IReadOnlyList<WorkflowLogItem>> ReadAsync<TVersion, TId>(IQueryable<TVersion> version, CancellationToken ct)
        where TVersion : EditorialVersion<TId>
        where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
    {
        var rows = await version.AsNoTracking()
            .SelectMany(v => v.WorkflowLog)
            .OrderBy(l => l.At).ThenBy(l => EF.Property<Guid>(l, VersionChildren.Id))
            .Select(l => new { l.FromState, l.ToState, l.UserId, l.At, l.Comment })
            .ToListAsync(ct);
        return [.. rows.Select(l => new WorkflowLogItem(
            l.FromState is { } from ? EnumText.ToText(from) : null, EnumText.ToText(l.ToState), l.UserId, l.At, l.Comment))];
    }
}
