using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses.ListCourses;

public sealed record ListCoursesQuery(string? State, string? Language, string? Experience, bool? Todo, string? Q, string? Cursor, int? Limit, string? Sort = null, bool? Mine = null, bool? Deleted = null)
    : IRequest<Result<Page<CourseListItem>>>;
