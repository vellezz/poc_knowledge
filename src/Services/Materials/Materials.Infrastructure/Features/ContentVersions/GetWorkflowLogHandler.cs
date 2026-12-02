using Materials.Application.Editorial;
using Materials.Application.Features.ContentVersions.GetWorkflowLog;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.ContentVersions;

/// <summary>Dziennik obiegu wersji materiału; wersja usuniętego materiału to 404.</summary>
internal sealed class GetWorkflowLogHandler(MaterialsReadDbContext db) : IRequestHandler<GetWorkflowLog, Result<IReadOnlyList<WorkflowLogItem>>>
{
    public async Task<Result<IReadOnlyList<WorkflowLogItem>>> Handle(GetWorkflowLog query, CancellationToken cancellationToken)
    {
        var exists = await (from v in db.ContentVersions
                            join c in db.Contents on v.ContentId equals c.Id
                            where v.Id == query.VersionId
                            select v.Id).AnyAsync(cancellationToken);
        if (!exists) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");
        return Result<IReadOnlyList<WorkflowLogItem>>.Success(
            await WorkflowLogReader.ReadAsync(db, query.VersionId, SubjectKind.Content, cancellationToken));
    }
}
