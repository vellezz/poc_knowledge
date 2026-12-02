namespace Materials.Application.Library.Features.MyCourses;

/// <summary>Lekcja kursu użytkownika: materiał i to, czy użytkownik go ukończył.</summary>
public sealed record MyLessonDto(Guid LessonId, Guid ContentId, bool Completed);
