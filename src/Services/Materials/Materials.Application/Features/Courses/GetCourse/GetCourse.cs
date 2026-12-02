using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses.GetCourse;

/// <summary>Kurs z listą wersji (<c>GET /v1/editorial/courses/{id}</c>).</summary>
public sealed record GetCourse(Guid CourseId) : IRequest<Result<CourseDetail>>;
