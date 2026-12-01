using Materials.Catalog.Application.Workflow;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Courses;

/// <summary>Dziennik obiegu wersji kursu (<c>GET /admin/course-versions/{id}/workflow-log</c>).</summary>
public sealed record GetCourseWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;
