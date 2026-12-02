using Materials.Application.Features.Courses.GetCourse;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Courses;

[ContractName("CoursesCourseDetail")]
public sealed record CourseDetail(
    Guid Id, string Slug, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<CourseVersionSummary> Versions);
