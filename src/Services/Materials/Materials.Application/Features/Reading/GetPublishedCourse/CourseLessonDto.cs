namespace Materials.Application.Features.Reading.GetPublishedCourse;

/// <summary>Lekcja: stały identyfikator <c>Lesson.Id</c> i materiał.</summary>
public sealed record CourseLessonDto(Guid LessonId, ContentSummary Content);
