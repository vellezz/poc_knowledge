using Materials.Application.Features.Workflow;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses;

/// <summary>Przejście wersji kursu (<c>POST /v1/editorial/course-versions/{id}/transitions</c>).</summary>
public sealed record TransitionCourseVersion(Guid VersionId, string? To, string? Comment, string UserId, EditorialGrants Grants) : IRequest<Result<TransitionResult>>;
