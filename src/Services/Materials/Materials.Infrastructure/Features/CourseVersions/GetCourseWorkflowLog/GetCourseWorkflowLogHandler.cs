using Materials.Application.Editorial;
using Materials.Application.Features;
using Materials.Application.Features.CourseVersions.GetCourseWorkflowLog;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.CourseVersions.GetCourseWorkflowLog;

internal sealed class GetCourseWorkflowLogHandler(MaterialsDbContext db)
    : IRequestHandler<GetCourseWorkflowLogQuery, Result<ItemList<WorkflowLogItem>>>
{
    public async Task<Result<ItemList<WorkflowLogItem>>> Handle(GetCourseWorkflowLogQuery query, CancellationToken cancellationToken)
    {
        var versionId = CourseVersionId.From(query.VersionId);
        var exists = await db.CourseVersions.AnyAsync(v => v.Id == versionId, cancellationToken);
        if (!exists) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");

        return new ItemList<WorkflowLogItem>(await WorkflowLogReader.ReadAsync<CourseVersion, CourseVersionId>(
            db.CourseVersions.Where(v => v.Id == versionId), cancellationToken));
    }
}
