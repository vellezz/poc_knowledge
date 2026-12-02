namespace Materials.Application.Features.Library.MyCourses;

/// <summary>Lekcja kursu użytkownika: materiał i to, czy użytkownik go ukończył.</summary>
public sealed record MyLessonDto(Guid LessonId, Guid ContentId, bool Completed);
