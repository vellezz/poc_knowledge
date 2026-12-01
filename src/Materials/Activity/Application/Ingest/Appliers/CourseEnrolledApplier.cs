using Materials.Activity.Application.Courses;

namespace Materials.Activity.Application.Ingest.Appliers;

/// <summary>
/// <c>course_enrolled</c>: zapis na kurs (jeden na użytkownika i kurs; <c>CourseEnrolled</c> tylko przy utworzeniu), ponowny
/// zapis przenosi zapis na wersję ze zdarzenia; potem sprawdzenie ukończenia kursu.
/// </summary>
internal sealed class CourseEnrolledApplier(EventChecks checks, EnrollmentService enrollments) : IClientEventApplier
{
    public string Type => ClientEventTypes.CourseEnrolled;

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct) => checks.CourseAsync(incoming, ct);

    public Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
        => enrollments.EnrollAsync(incoming.UserId, preparation.Course!, incoming.OccurredAt, ct);
}
