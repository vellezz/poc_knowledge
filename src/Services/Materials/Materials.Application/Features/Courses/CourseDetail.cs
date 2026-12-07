using Materials.Application.Features.Courses.GetCourse;

namespace Materials.Application.Features.Courses;

public sealed record CourseDetail(
    Guid Id, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<CourseVersionSummary> Versions);
