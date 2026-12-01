namespace Materials.Activity.Domain.ClientEvents;

/// <summary><c>course_enrolled</c>: zapis na kurs w wersji (ponowny zapis przenosi zapis na tę wersję).</summary>
public sealed record EnrollInCourse(Guid ClientEventId, DateTimeOffset OccurredAt, Guid CourseId, Guid CourseVersionId)
    : ClientEvent(ClientEventId, OccurredAt)
{
    public override string Type => ClientEventTypes.CourseEnrolled;
}
