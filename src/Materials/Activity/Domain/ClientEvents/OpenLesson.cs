namespace Materials.Activity.Domain.ClientEvents;

/// <summary><c>lesson_opened</c>: ostatnia otwarta lekcja kursu, na który użytkownik jest zapisany.</summary>
public sealed record OpenLesson(Guid ClientEventId, DateTimeOffset OccurredAt, Guid CourseId, Guid LessonId) : ClientEvent(ClientEventId, OccurredAt)
{
    public override string Type => ClientEventTypes.LessonOpened;
}
