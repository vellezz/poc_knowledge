using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using GetCourseWorkflowLogQuery = Materials.Application.Features.CourseVersions.GetCourseWorkflowLog.GetCourseWorkflowLog;

namespace Materials.Infrastructure.Features.CourseVersions.GetCourseWorkflowLog;

internal sealed class GetCourseWorkflowLogHandler(MaterialsDbContext db)
    : IRequestHandler<GetCourseWorkflowLogQuery, Result<IReadOnlyList<WorkflowLogItem>>>
{
    public async Task<Result<IReadOnlyList<WorkflowLogItem>>> Handle(GetCourseWorkflowLogQuery query, CancellationToken cancellationToken)
    {
        var versionId = CourseVersionId.From(query.VersionId);
        var exists = await db.CourseVersions.AnyAsync(
            v => v.Id == versionId && db.Courses.Any(c => c.Id == v.CourseId && !c.IsDeleted), cancellationToken);
        if (!exists) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");

        return Result<IReadOnlyList<WorkflowLogItem>>.Success(
            await WorkflowLogReader.ReadAsync(db, query.VersionId, SubjectKind.Course, cancellationToken));
    }
}
