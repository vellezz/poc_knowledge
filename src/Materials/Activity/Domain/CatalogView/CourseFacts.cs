using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Enrollments;

namespace Materials.Activity.Domain.CatalogView;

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

    /// <summary>
    /// Czy zapis na kurs <paramref name="claimedCourseId"/> może dotyczyć tej wersji w <paramref name="experience"/>: <c>null</c>
    /// albo powód — wersja innego kursu (<c>unknown_course</c>), poza experience (<c>not_in_experience</c>).
    /// </summary>
    public string? Refuses(Guid claimedCourseId, string experience)
        => CourseId != claimedCourseId ? IgnoreReason.UnknownCourse
            : Serves(experience) ? null
            : IgnoreReason.NotInExperience;
}
