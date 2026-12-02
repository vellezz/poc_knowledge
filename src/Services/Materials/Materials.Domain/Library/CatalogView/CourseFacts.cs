using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;

namespace Materials.Domain.Library.CatalogView;

/// <summary>Wersja kursu z Katalogu (dostępna jak wersja materiału) z lekcjami w kolejności i experience.</summary>
public sealed record CourseFacts(
    Guid CourseId,
    Guid CourseVersionId,
    string Language,
    IReadOnlyList<LessonFact> Lessons,
    IReadOnlyList<string> Experiences)
{
    /// <summary>Warunek ukończenia kursu w tej wersji.</summary>
    public CourseCompletionPolicy Completion => CourseCompletionPolicy.For(this);

    public bool Serves(string experience) => ExperienceAudience.Includes(Experiences, experience);

    public bool HasLesson(Guid lessonId) => Lessons.Any(l => l.LessonId == lessonId);

    /// <summary>Czy któraś lekcja tej wersji uczy materiału <paramref name="contentId"/>.</summary>
    public bool Teaches(Guid contentId) => Lessons.Any(l => l.ContentId == contentId);
}
