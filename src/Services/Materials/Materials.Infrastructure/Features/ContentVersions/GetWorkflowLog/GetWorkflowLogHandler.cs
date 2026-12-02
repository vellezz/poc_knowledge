using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using GetWorkflowLogQuery = Materials.Application.Features.ContentVersions.GetWorkflowLog.GetWorkflowLog;

namespace Materials.Infrastructure.Features.ContentVersions.GetWorkflowLog;

internal sealed class GetWorkflowLogHandler(MaterialsDbContext db) : IRequestHandler<GetWorkflowLogQuery, Result<IReadOnlyList<WorkflowLogItem>>>
{
    public async Task<Result<IReadOnlyList<WorkflowLogItem>>> Handle(GetWorkflowLogQuery query, CancellationToken cancellationToken)
    {
        var versionId = ContentVersionId.From(query.VersionId);
        var exists = await db.ContentVersions.AnyAsync(
            v => v.Id == versionId && db.Contents.Any(c => c.Id == v.ContentId && !c.IsDeleted), cancellationToken);
        if (!exists) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");

        return Result<IReadOnlyList<WorkflowLogItem>>.Success(
            await WorkflowLogReader.ReadAsync(db, query.VersionId, SubjectKind.Content, cancellationToken));
    }
}
