using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Courses;

/// <summary>Kurs z listą wersji (<c>GET /admin/courses/{id}</c>).</summary>
public sealed record GetCourse(Guid CourseId) : IRequest<Result<CourseDetail>>;
