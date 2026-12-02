using Materials.Application.Features.Reading;

namespace Materials.Application.Availability;

public sealed record AvailableCourseVersion(
    Guid CourseId,
    Guid VersionId,
    string Language,
    IReadOnlyList<LessonRef> Lessons,
    IReadOnlyList<string> Experiences);
