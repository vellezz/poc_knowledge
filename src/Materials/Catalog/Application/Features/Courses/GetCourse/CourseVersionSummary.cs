using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Application.Features.Courses;

public sealed record CourseVersionSummary(
    Guid Id, string Language, int VersionNo, string State, string Title, bool IsMajorChange,
    DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, Guid? SourceVersionId, bool IsStale);
