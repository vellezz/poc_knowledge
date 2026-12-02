namespace Materials.Application.Features.Library.MyCourses;

public sealed record MyLessonDto(Guid LessonId, Guid ContentId, bool Completed);
