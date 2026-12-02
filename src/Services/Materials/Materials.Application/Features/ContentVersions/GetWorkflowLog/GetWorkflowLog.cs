using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.GetWorkflowLog;

/// <summary>Dziennik obiegu wersji (<c>GET /v1/editorial/versions/{id}/workflow-log</c>).</summary>
public sealed record GetWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;
