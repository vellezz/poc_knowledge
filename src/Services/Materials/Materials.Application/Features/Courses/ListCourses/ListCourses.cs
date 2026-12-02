using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses.ListCourses;

/// <summary>Lista kursów dla panelu (<c>GET /v1/editorial/courses</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record ListCourses(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<CourseListItem>>>;
