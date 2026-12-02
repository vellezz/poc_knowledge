using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetCourseWorkflowLog;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetCourseWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;
