namespace Materials.Application.Features.Courses.DuplicateCourse;

/// <summary>Nowy kurs i jego pierwszy szkic.</summary>
/// <param name="CourseId">Identyfikator nowego kursu.</param>
/// <param name="VersionId">Identyfikator szkicu w nowym kursie.</param>
public sealed record DuplicatedCourse(Guid CourseId, Guid VersionId);
