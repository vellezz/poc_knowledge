using Materials.Catalog.Application.Features.Workflow;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Dziennik obiegu wersji kursu (<c>GET /v1/editorial/course-versions/{id}/workflow-log</c>).</summary>
public sealed record GetCourseWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;
