using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments.Events;

namespace Materials.Domain.Library.Enrollments;

/// <summary>
/// Zapis użytkownika na kurs: jeden na użytkownika i kurs, w jednej wersji kursu. Ponowny zapis przenosi go na nową wersję
/// (data zapisu zostaje). Kurs jest ukończony, gdy użytkownik ukończył materiał każdej lekcji wersji zapisu
/// (<see cref="CourseCompletionPolicy"/>); ukończenie ustawia się raz i się nie cofa.
/// </summary>
/// <remarks>
/// Równoległe pierwsze zapisy na ten sam kurs rozstrzyga indeks unikalny (użytkownik, kurs): przegrany jest wykonywany ponownie
/// i przenosi istniejący zapis. Dwa równoległe ukończenia tego samego zapisu — wersja wiersza: drugie widzi ukończony zapis.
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

    /// <summary>Ostatnio otwarta lekcja (zastępuje poprzednią).</summary>
    public Guid? LastLessonId { get; private set; }

    public DateTimeOffset EnrolledAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Zapis na wersję kursu: <see cref="CourseEnrolled"/>, po którym sprawdza się ukończenie (lekcje ukończone wcześniej się liczą).</summary>
    public static Enrollment Enroll(UserId userId, CourseFacts course, DateTimeOffset at)
    {
        var enrollment = new Enrollment(EnrollmentId.New(), userId, course.CourseId, course.CourseVersionId, at);
        enrollment.Raise(new CourseEnrolled(userId, course.CourseId, course.CourseVersionId, course.Language, at));
        return enrollment;
    }

    /// <summary>
    /// Ponowny zapis: przeniesienie na wersję <paramref name="course"/> (data zapisu zostaje), po którym sprawdza się ukończenie
    /// w nowej wersji (<see cref="EnrollmentMoved"/>). Zapis na tę samą wersję niczego nie zmienia.
    /// </summary>
    public Result MoveTo(CourseFacts course, DateTimeOffset at)
    {
        if (course.CourseVersionId == CourseVersionId) return Result.Success();
        CourseVersionId = course.CourseVersionId;
        Raise(new EnrollmentMoved(UserId, CourseId, CourseVersionId, at));
        return Result.Success();
    }

    /// <summary>Otwarcie lekcji wersji zapisu w experience czytelnika: ostatnia otwarta lekcja.</summary>
    public Result OpenLesson(CourseFacts course, string experience, Guid lessonId)
    {
        if (!course.Serves(experience)) return LibraryErrors.NotInExperience;
        if (!course.HasLesson(lessonId)) return EnrollmentErrors.UnknownLesson;
        LastLessonId = lessonId;
        return Result.Success();
    }

    /// <summary>
    /// Ukończenie kursu, gdy użytkownik ukończył materiał każdej lekcji wersji zapisu (<paramref name="completedLessonContents"/>:
    /// ile z <see cref="CourseCompletionPolicy.RequiredContents"/>): jedno <see cref="CourseCompleted"/>. Ukończony zapis, fakty
    /// innej wersji i niespełniony warunek niczego nie zmieniają.
    /// </summary>
    public void CompleteWhenSatisfied(CourseFacts course, int completedLessonContents, DateTimeOffset at)
    {
        if (CompletedAt is not null) return;
        if (course.CourseVersionId != CourseVersionId) return;
        if (!course.Completion.IsSatisfiedBy(completedLessonContents)) return;
        CompletedAt = at;
        Raise(new CourseCompleted(UserId, CourseId, CourseVersionId, course.Language, at));
    }
}
