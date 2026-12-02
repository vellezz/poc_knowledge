using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetCourseWorkflowLog;

/// <summary>Dziennik obiegu wersji kursu (<c>GET /v1/editorial/course-versions/{id}/workflow-log</c>).</summary>
public sealed record GetCourseWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;
