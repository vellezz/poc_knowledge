using Materials.Catalog.Application.Features.Workflow;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Miękkie usunięcie kursu (<c>DELETE /v1/editorial/courses/{id}</c>).</summary>
public sealed record DeleteCourse(Guid CourseId, string UserId, EditorialGrants Grants) : IRequest<Result<Done>>;
