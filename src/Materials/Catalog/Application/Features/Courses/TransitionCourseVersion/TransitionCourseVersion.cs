using Materials.Catalog.Application.Features.Workflow;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Przejście wersji kursu (<c>POST /admin/course-versions/{id}/transitions</c>).</summary>
public sealed record TransitionCourseVersion(Guid VersionId, string? To, string? Comment, string UserId, string Role) : IRequest<Result<TransitionResult>>;
