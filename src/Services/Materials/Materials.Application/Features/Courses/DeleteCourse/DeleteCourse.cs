using Materials.Application.Features.Workflow;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses;

/// <summary>Miękkie usunięcie kursu (<c>DELETE /v1/editorial/courses/{id}</c>).</summary>
public sealed record DeleteCourse(Guid CourseId, string UserId, EditorialGrants Grants) : IRequest<Result<Done>>;
