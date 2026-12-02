using Materials.Domain.Common;

namespace Materials.Application.Features.Courses.ListCourses;

public sealed record CourseListItem(
    Guid Id, string Slug, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<CourseListVersion> Versions);
