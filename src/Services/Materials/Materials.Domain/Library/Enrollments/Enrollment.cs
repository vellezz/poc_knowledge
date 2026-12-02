using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments.Events;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Enrollments;

/// <summary>
/// Zapis użytkownika na kurs: jeden na użytkownika i kurs, w jednej wersji kursu. Ponowny zapis przenosi go na nową wersję
/// (data zapisu zostaje). Kurs jest ukończony, gdy użytkownik ukończył materiał każdej lekcji wersji zapisu
/// (<see cref="CourseCompletionPolicy"/>); ukończenie ustawia się raz i się nie cofa.
/// </summary>
/// <remarks>
/// O utworzeniu i ukończeniu rozstrzyga zapis atomowo (<see cref="IEnrollmentRepository.AddOrMoveAsync"/>,
/// <see cref="IEnrollmentRepository.TryCompleteAsync"/>); zapis odnotowuje to, co zaszło (<see cref="RecordEnrolled"/>,
/// <see cref="RecordCompleted"/>), więc zdarzenie powstaje tylko wtedy, gdy zmiana naprawdę nastąpiła.
/// </remarks>
public sealed class Enrollment : AggregateRoot<EnrollmentId>
{
    private Enrollment()
    {
    }

    private Enrollment(EnrollmentId id, UserId userId, Guid courseId, Guid courseVersionId, DateTimeOffset enrolledAt)
        : base(id)
    {
        UserId = userId;
        CourseId = courseId;
        CourseVersionId = courseVersionId;
        EnrolledAt = enrolledAt;
    }

    public UserId UserId { get; private set; }

    public Guid CourseId { get; private set; }

    public Guid CourseVersionId { get; private set; }

    public Guid? LastLessonId { get; private set; }

    public DateTimeOffset EnrolledAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public bool IsOpen => CompletedAt is null;

    /// <summary>Zapis na wersję kursu: nowy zapis albo przeniesienie istniejącego na tę wersję (rozstrzyga zapis).</summary>
    public static Enrollment Enroll(UserId userId, CourseFacts course, DateTimeOffset at)
        => new(EnrollmentId.New(), userId, course.CourseId, course.CourseVersionId, at);

    /// <summary>Zapis powstał (nie był przeniesieniem): <see cref="CourseEnrolled"/>.</summary>
    public void RecordEnrolled(CourseFacts course)
    {
        EnsureThisVersion(course);
        Raise(new CourseEnrolled(UserId, CourseId, CourseVersionId, course.Language, EnrolledAt));
    }

    /// <summary>Zapis zajął ukończenie kursu (warunkowa zmiana otwartego zapisu): jedno <see cref="CourseCompleted"/>.</summary>
    public void RecordCompleted(CourseFacts course, DateTimeOffset at)
    {
        EnsureThisVersion(course);
        if (!IsOpen)
            throw new InvalidOperationException("Kurs jest już ukończony.");
        CompletedAt = at;
        Raise(new CourseCompleted(UserId, CourseId, CourseVersionId, course.Language, at));
    }

    private void EnsureThisVersion(CourseFacts course)
    {
        if (course.CourseId != CourseId || course.CourseVersionId != CourseVersionId)
            throw new InvalidOperationException($"Wersja kursu {course.CourseVersionId} nie jest wersją zapisu ({CourseVersionId}).");
    }
}
