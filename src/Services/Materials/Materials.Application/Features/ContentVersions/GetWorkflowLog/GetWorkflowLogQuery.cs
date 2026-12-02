using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.GetWorkflowLog;

public sealed record GetWorkflowLogQuery(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;
