using Materials.Domain.Common;

namespace Materials.Application.Features.Courses.GetCourse;

public sealed record CourseVersionSummary(
    Guid Id, string Language, int VersionNo, string State, string Title, bool IsMajorChange,
    DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, Guid? SourceVersionId, bool IsStale);
