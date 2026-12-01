using Materials.Activity.Application.Courses;
using Materials.Activity.Domain.ClientEvents;

namespace Materials.Activity.Application.Features.Ingest.Appliers;

/// <summary>
/// <c>course_enrolled</c>: zapis na kurs (jeden na użytkownika i kurs; <c>CourseEnrolled</c> tylko przy utworzeniu), ponowny
/// zapis przenosi zapis na wersję ze zdarzenia; potem sprawdzenie ukończenia kursu.
/// </summary>
internal sealed class CourseEnrolledApplier(EventChecks checks, EnrollmentService enrollments) : ClientEventApplier<EnrollInCourse>
{
    public override string Type => ClientEventTypes.CourseEnrolled;

    protected override Task<Preparation> PrepareAsync(IncomingEvent incoming, EnrollInCourse e, CancellationToken ct)
        => checks.CourseAsync(e, incoming.Experience, ct);

    protected override Task ApplyAsync(IncomingEvent incoming, EnrollInCourse e, Preparation preparation, CancellationToken ct)
        => enrollments.EnrollAsync(incoming.UserId, preparation.Course!, e.OccurredAt, ct);
}
