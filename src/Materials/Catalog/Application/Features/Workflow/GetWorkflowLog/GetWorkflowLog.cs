using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Dziennik obiegu wersji (<c>GET /admin/versions/{id}/workflow-log</c>).</summary>
public sealed record GetWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;
