using Materials.Activity.Application.Courses;

namespace Materials.Activity.Application.Ingest.Appliers;

/// <summary>
/// <c>lesson_opened</c>: ostatnia otwarta lekcja kursu. Wymaga zapisu na kurs (<c>not_enrolled</c>) i lekcji należącej
/// do wersji kursu z zapisu (<c>unknown_lesson</c>); wersja musi być dostępna (<c>unknown_course</c>) i przypisana do
/// experience z tokenu (<c>not_in_experience</c>).
/// </summary>
internal sealed class LessonOpenedApplier(EventChecks checks, EnrollmentService enrollments) : IClientEventApplier
{
    public string Type => ClientEventTypes.LessonOpened;

    public async Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct)
    {
        if (incoming.Event is not { CourseId: { } courseId, LessonId: { } lessonId })
            return Preparation.Ignore(IgnoreReason.InvalidValue);

        if (await enrollments.EnrolledVersionAsync(incoming.UserId, courseId, ct) is not { } courseVersionId)
            return Preparation.Ignore(IgnoreReason.NotEnrolled);

        var course = await checks.CourseVersionAsync(courseVersionId, ct);
        if (course is null)
            return Preparation.Ignore(IgnoreReason.UnknownCourse);
        if (!course.Experiences.Contains(incoming.Experience, StringComparer.Ordinal))
            return Preparation.Ignore(IgnoreReason.NotInExperience);
        return course.Lessons.Any(l => l.LessonId == lessonId) ? Preparation.For(course) : Preparation.Ignore(IgnoreReason.UnknownLesson);
    }

    public Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
        => enrollments.SetLastLessonAsync(incoming.UserId, incoming.Event.CourseId!.Value, incoming.Event.LessonId!.Value, ct);
}
