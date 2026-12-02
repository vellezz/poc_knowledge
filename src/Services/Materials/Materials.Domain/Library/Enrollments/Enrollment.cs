using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments.Events;
using Materials.Domain.Library.Progress;

namespace Materials.Domain.Library.Enrollments;

/// <summary>
/// Zapis użytkownika na kurs: jeden na użytkownika i kurs, w jednej wersji kursu. Ponowny zapis przenosi go na nową wersję
/// (data zapisu zostaje). Kurs jest ukończony, gdy użytkownik ukończył materiał każdej lekcji wersji zapisu
/// (<see cref="CourseCompletionPolicy"/>, ukończenia z postępu); ukończenie ustawia się raz i się nie cofa.
/// </summary>
/// <remarks>
/// Równoległe pierwsze zapisy na ten sam kurs rozstrzyga indeks unikalny (użytkownik, kurs): przegrany wykonuje się ponownie
/// i przenosi istniejący zapis. Rozstrzygnięcia o ukończeniu jednego użytkownika szereguje jego wiersz <c>Learner</c>.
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

    /// <summary>Czas przeniesienia zapisu na bieżącą wersję; <c>null</c>, gdy zapis jest w wersji, w której powstał.</summary>
    public DateTimeOffset? MovedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Zapis na wersję kursu: <see cref="CourseEnrolled"/>.</summary>
    public static Enrollment Enroll(UserId userId, CourseFacts course, DateTimeOffset at)
    {
        var enrollment = new Enrollment(EnrollmentId.New(), userId, course.CourseId, course.CourseVersionId, at);
        enrollment.Raise(new CourseEnrolled(userId, course.CourseId, course.CourseVersionId, course.Language, at));
        return enrollment;
    }

    /// <summary>Ponowny zapis: przeniesienie na wersję <paramref name="course"/> (data zapisu zostaje); ta sama wersja niczego nie zmienia.</summary>
    public Result MoveTo(CourseFacts course, DateTimeOffset at)
    {
        if (course.CourseVersionId == CourseVersionId) return Result.Success();
        CourseVersionId = course.CourseVersionId;
        MovedAt = at;
        return Result.Success();
    }

    /// <summary>Otwarcie lekcji wersji zapisu: ostatnia otwarta lekcja.</summary>
    public Result OpenLesson(CourseFacts course, Guid lessonId)
    {
        if (!course.HasLesson(lessonId)) return EnrollmentErrors.UnknownLesson;
        LastLessonId = lessonId;
        return Result.Success();
    }

    /// <summary>
    /// Ukończenie kursu, gdy użytkownik ukończył materiał każdej lekcji wersji zapisu (<paramref name="completed"/>: ukończone
    /// materiały): jedno <see cref="CourseCompleted"/>. Czas wynika z faktów — późniejszy z ostatniego ukończenia lekcji i wejścia
    /// zapisu w bieżącą wersję. Ukończony zapis, fakty innej wersji i niespełniony warunek niczego nie zmieniają.
    /// </summary>
    public void CompleteWhenLessonsCompleted(CourseFacts course, IReadOnlyCollection<CompletedContent> completed)
    {
        var lessons = completed.Where(c => course.Completion.RequiredContents.Contains(c.ContentId)).ToList();
        if (CompletedAt is not null) return;
        if (course.CourseVersionId != CourseVersionId) return;
        if (!course.Completion.IsSatisfiedBy(lessons.Select(c => c.ContentId).Distinct().Count())) return;
        var lastLesson = lessons.Max(c => c.CompletedAt);
        var inVersionSince = MovedAt ?? EnrolledAt;
        CompletedAt = lastLesson > inVersionSince ? lastLesson : inVersionSince;
        Raise(new CourseCompleted(UserId, CourseId, CourseVersionId, course.Language, CompletedAt.Value));
    }
}
