using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Lista kursów dla panelu (<c>GET /v1/editorial/courses</c>).</summary>
public sealed record ListCourses(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<CourseListItem>>>;
