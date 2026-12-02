using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses.ListCourses;

public sealed record ListCourses(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<CourseListItem>>>;
