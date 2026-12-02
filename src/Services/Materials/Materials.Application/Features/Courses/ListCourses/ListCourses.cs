using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.Courses.ListCourses;

/// <summary>Lista kursów dla panelu (<c>GET /v1/editorial/courses</c>).</summary>
public sealed record ListCourses(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<CourseListItem>>>;
