using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses.GetCourse;

/// <summary>Kurs z listą wersji (<c>GET /v1/editorial/courses/{id}</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetCourse(Guid CourseId) : IRequest<Result<CourseDetail>>;
