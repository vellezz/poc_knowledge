using Materials.Domain.Common;

namespace Materials.Application.Features.Courses;

public sealed record CourseDetail(
    Guid Id, string Slug, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<CourseVersionSummary> Versions);
