namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

/// <summary>Typy zdarzeń klienta (pole <c>type</c>).</summary>
public static class ClientEventTypes
{
    public const string ContentOpened = "content_opened";
    public const string Progress = "progress";
    public const string ChecklistItem = "checklist_item";
    public const string Rating = "rating";
    public const string FavoriteAdded = "favorite_added";
    public const string FavoriteRemoved = "favorite_removed";
    public const string CourseEnrolled = "course_enrolled";
    public const string LessonOpened = "lesson_opened";
}
