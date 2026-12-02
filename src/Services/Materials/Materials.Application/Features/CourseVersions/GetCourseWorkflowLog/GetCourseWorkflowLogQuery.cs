using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetCourseWorkflowLog;

public sealed record GetCourseWorkflowLogQuery(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;
