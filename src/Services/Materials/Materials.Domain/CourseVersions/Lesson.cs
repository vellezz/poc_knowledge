using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

/// <summary>
/// Lekcja kursu: materiał na pozycji <see cref="Order"/> w module. Identyfikator jest stabilny, dopóki lekcja zostaje
/// w tym samym module (biblioteka przechowuje ostatnio otwartą lekcję).
/// </summary>
public sealed class Lesson
{
    private Lesson()
    {
    }

    internal Lesson(ContentId contentId, int order)
    {
        Id = LessonId.New();
        ContentId = contentId;
        Order = order;
    }

    public LessonId Id { get; private set; }

    public ContentId ContentId { get; private set; }

    public int Order { get; private set; }

    internal void MoveTo(int order) => Order = order;
}
