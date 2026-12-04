using Materials.Application.Editorial;
using Materials.Application.Features;
using Materials.Application.Features.ContentVersions.GetWorkflowLog;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.ContentVersions.GetWorkflowLog;

internal sealed class GetWorkflowLogHandler(MaterialsDbContext db) : IRequestHandler<GetWorkflowLogQuery, Result<ItemList<WorkflowLogItem>>>
{
    public async Task<Result<ItemList<WorkflowLogItem>>> Handle(GetWorkflowLogQuery query, CancellationToken cancellationToken)
    {
        var versionId = ContentVersionId.From(query.VersionId);
        var exists = await db.ContentVersions.AnyAsync(v => v.Id == versionId, cancellationToken);
        if (!exists) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");

        return new ItemList<WorkflowLogItem>(await WorkflowLogReader.ReadAsync<ContentVersion, ContentVersionId>(
            db.ContentVersions.Where(v => v.Id == versionId), cancellationToken));
    }
}
