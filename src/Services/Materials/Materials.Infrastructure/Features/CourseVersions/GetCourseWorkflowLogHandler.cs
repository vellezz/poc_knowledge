using Materials.Application.Editorial;
using Materials.Application.Features.CourseVersions.GetCourseWorkflowLog;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.CourseVersions;

/// <summary>Dziennik obiegu wersji kursu; wersja usuniętego kursu to 404.</summary>
internal sealed class GetCourseWorkflowLogHandler(MaterialsReadDbContext db)
    : IRequestHandler<GetCourseWorkflowLog, Result<IReadOnlyList<WorkflowLogItem>>>
{
    public async Task<Result<IReadOnlyList<WorkflowLogItem>>> Handle(GetCourseWorkflowLog query, CancellationToken cancellationToken)
    {
        var exists = await (from v in db.CourseVersions
                            join c in db.Courses on v.CourseId equals c.Id
                            where v.Id == query.VersionId
                            select v.Id).AnyAsync(cancellationToken);
        if (!exists) return Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");
        return Result<IReadOnlyList<WorkflowLogItem>>.Success(
            await WorkflowLogReader.ReadAsync(db, query.VersionId, SubjectKind.Course, cancellationToken));
    }
}
