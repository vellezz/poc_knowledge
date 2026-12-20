using Materials.Domain.Common;

namespace Materials.Application.Features.Courses.ListCourses;

public sealed record CourseListVersion(
    Guid Id, string Language, int VersionNo, string State, string Title, IReadOnlyList<string> Experiences, DateOnly? ReviewDueAt, bool IsStale,
    DateTimeOffset? PublishAt);
