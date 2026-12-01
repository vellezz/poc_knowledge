namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Lekcja wersji kursu: identyfikator <c>Lesson.Id</c> i materiał (bez streszczenia).</summary>
public sealed record LessonRef(Guid LessonId, Guid ContentId);
