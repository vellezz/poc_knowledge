using Materials.Application.Library.Ports;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Library.Completion;

/// <summary>
/// Drugi krok komend, po których kurs może się ukończyć — wołany jawnie w handlerze, w tej samej transakcji. To opisany wyjątek
/// od „jedna komenda, jeden agregat”: ukończenie kursu (<c>CourseCompleted</c>) zostaje widoczne w tym samym żądaniu co
/// ukończenie ostatniej lekcji albo zapis na kurs.
/// </summary>
/// <remarks>
/// Każdy krok zmienia wiersz <see cref="Learner"/> użytkownika (ukończenie materiału, zapis, przeniesienie), więc wersja tego
/// wiersza szereguje równoległe rozstrzygnięcia: przegrany wykonuje się ponownie i widzi zmianę zwycięzcy.
/// </remarks>
internal sealed class CourseCompletion(ILearnerRepository learners, IEnrollmentRepository enrollments, ICatalogFacts catalog)
{
    /// <summary>
    /// Materiał właśnie ukończony (pierwszy raz dla uczestnika): uczestnik go odnotowuje, a otwarte zapisy, których wersja ma
    /// lekcję z tym materiałem, rozstrzygają ukończenie kursu. Nieukończony postęp i ukończenie już odnotowane niczego nie zmieniają.
    /// </summary>
    public async Task NoteContentCompletedAsync(ContentProgress progress, CancellationToken ct)
    {
        if (progress.CompletedAt is not { } completedAt) return;
        var learner = await LearnerOfAsync(progress.UserId, ct);
        if (learner.HasCompleted(progress.ContentId)) return;
        learner.NoteContentCompleted(progress.ContentId, completedAt);
        var open = await enrollments.OpenOfUserAsync(progress.UserId, ct);
        var courses = await catalog.GetCourseVersionsAsync([.. open.Select(e => e.CourseVersionId).Distinct()], ct);
        foreach (var enrollment in open)
            if (courses.TryGetValue(enrollment.CourseVersionId, out var course) && course.Teaches(progress.ContentId)) enrollment.CompleteWhenLessonsCompleted(course, learner);
    }

    /// <summary>Zapis na kurs albo przeniesienie zapisu: uczestnik je odnotowuje, a zapis rozstrzyga ukończenie (lekcje ukończone wcześniej się liczą).</summary>
    public async Task NoteEnrollmentAsync(Enrollment enrollment, CourseFacts course, CancellationToken ct)
    {
        var learner = await LearnerOfAsync(enrollment.UserId, ct);
        learner.NoteEnrollment(enrollment.CourseId, enrollment.CourseVersionId);
        enrollment.CompleteWhenLessonsCompleted(course, learner);
    }

    private async Task<Learner> LearnerOfAsync(UserId userId, CancellationToken ct)
        => await learners.FindAsync(userId, ct) ?? learners.Add(Learner.For(userId));
}
