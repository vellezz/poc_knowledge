using Materials.Domain.Codes;
using Materials.Domain.Library.Enrollments;

namespace Materials.Domain.Library.CatalogView;

public sealed record CourseFacts(
    Guid CourseId,
    Guid CourseVersionId,
    LanguageCode Language,
    IReadOnlyList<LessonFact> Lessons,
    IReadOnlyList<ExperienceCode> Experiences)
{
    public CourseCompletionPolicy Completion => CourseCompletionPolicy.For(this);

    public bool Serves(ExperienceCode experience) => Experiences.Contains(experience);

    public bool HasLesson(Guid lessonId) => Lessons.Any(l => l.LessonId == lessonId);

    public bool Teaches(Guid contentId) => Lessons.Any(l => l.ContentId == contentId);
}
