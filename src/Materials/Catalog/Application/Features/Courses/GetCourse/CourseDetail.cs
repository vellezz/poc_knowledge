using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Application.Features.Courses;

public sealed record CourseDetail(
    Guid Id, string Slug, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<CourseVersionSummary> Versions);
