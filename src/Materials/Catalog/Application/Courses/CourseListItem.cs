using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Application.Courses;

public sealed record CourseListItem(
    Guid Id, string Slug, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<CourseListVersion> Versions);
