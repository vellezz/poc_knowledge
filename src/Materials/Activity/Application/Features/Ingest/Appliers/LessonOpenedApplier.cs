using Materials.Activity.Application.Courses;
using Materials.Activity.Domain.ClientEvents;

namespace Materials.Activity.Application.Features.Ingest.Appliers;

/// <summary>
/// <c>lesson_opened</c>: ostatnia otwarta lekcja kursu. Wymaga zapisu na kurs (<c>not_enrolled</c>) i lekcji należącej
/// do wersji kursu z zapisu (<c>unknown_lesson</c>); wersja musi być dostępna (<c>unknown_course</c>) i przypisana do
/// experience z tokenu (<c>not_in_experience</c>).
/// </summary>
internal sealed class LessonOpenedApplier(EventChecks checks, EnrollmentService enrollments) : ClientEventApplier<OpenLesson>
{
    public override string Type => ClientEventTypes.LessonOpened;

    protected override async Task<Preparation> PrepareAsync(IncomingEvent incoming, OpenLesson e, CancellationToken ct)
    {
        if (await enrollments.EnrolledVersionAsync(incoming.UserId, e.CourseId, ct) is not { } courseVersionId)
            return Preparation.Ignore(IgnoreReason.NotEnrolled);

        var course = await checks.CourseVersionAsync(courseVersionId, ct);
        if (course is null)
            return Preparation.Ignore(IgnoreReason.UnknownCourse);
        if (!course.Serves(incoming.Experience))
            return Preparation.Ignore(IgnoreReason.NotInExperience);
        return course.HasLesson(e.LessonId) ? Preparation.For(course) : Preparation.Ignore(IgnoreReason.UnknownLesson);
    }

    protected override Task ApplyAsync(IncomingEvent incoming, OpenLesson e, Preparation preparation, CancellationToken ct)
        => enrollments.SetLastLessonAsync(incoming.UserId, e.CourseId, e.LessonId, ct);
}
