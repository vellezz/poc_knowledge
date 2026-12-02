using Materials.Application.BuildingBlocks;
using Materials.Application.Library.Ports;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Enrollments.Events;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Library.Completion;

/// <summary>
/// Po zapisie na kurs (<see cref="CourseEnrolled"/>) i przeniesieniu zapisu na inną wersję (<see cref="EnrollmentMoved"/>)
/// sprawdza ukończenie kursu w wersji zapisu: lekcje ukończone przed zapisem się liczą
/// (<see cref="Enrollment.CompleteWhenSatisfied"/>, czas zdarzenia zapisu).
/// </summary>
/// <remarks>Ukończenia lekcji czyta blokująco, po zapisie zapisu na kurs (para z <see cref="CompleteCoursesTeachingCompletedContent"/>).</remarks>
internal sealed class CompleteCourseOfChangedEnrollment(
    IEnrollmentRepository enrollments, IContentProgressRepository progresses, ICatalogFacts catalog)
    : IDomainEventHandler<CourseEnrolled>, IDomainEventHandler<EnrollmentMoved>
{
    public Task HandleAsync(CourseEnrolled enrolled, CancellationToken ct) => CompleteWhenSatisfiedAsync(enrolled.UserId, enrolled.CourseId, enrolled.OccurredAt, ct);

    public Task HandleAsync(EnrollmentMoved moved, CancellationToken ct) => CompleteWhenSatisfiedAsync(moved.UserId, moved.CourseId, moved.OccurredAt, ct);

    private async Task CompleteWhenSatisfiedAsync(UserId userId, Guid courseId, DateTimeOffset at, CancellationToken ct)
    {
        var enrollment = await enrollments.FindAsync(userId, courseId, ct);
        var course = enrollment is null ? null : await catalog.GetCourseVersionAsync(enrollment.CourseVersionId, ct);
        if (enrollment is null || course is null) return;
        var completedLessonContents = await progresses.CountCompletedAsync(userId, course.Completion.RequiredContents, ct);
        enrollment.CompleteWhenSatisfied(course, completedLessonContents, at);
    }
}
