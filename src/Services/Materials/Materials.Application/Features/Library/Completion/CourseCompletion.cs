using Materials.Application.Features.Library.Ports;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Features.Library.Completion;

/// <summary>
/// Drugi krok komend, po których kurs może się ukończyć — wołany jawnie w handlerze, w tej samej transakcji. To opisany wyjątek
/// od „jedna komenda, jeden agregat”: ukończenie kursu (<c>CourseCompleted</c>) zostaje widoczne w tym samym żądaniu co
/// ukończenie ostatniej lekcji albo zapis na kurs. Ukończenia lekcji to zapisane ukończenia z postępu plus te, które komenda
/// właśnie rozstrzygnęła w pamięci. Wołający dotknął już wiersza <c>Learner</c> użytkownika (szeregowanie).
/// </summary>
internal sealed class CourseCompletion(IEnrollmentRepository enrollments, IContentProgressRepository progresses, ICatalogFacts catalog)
{
    /// <summary>Postęp zmieniony przez komendę: otwarte zapisy, których wersja uczy ukończonego materiału, rozstrzygają ukończenie kursu.</summary>
    public async Task NoteContentsCompletedAsync(UserId userId, IReadOnlyCollection<ContentProgress> changed, CancellationToken ct)
    {
        var completedNow = changed.Where(p => p.CompletedAt is not null).ToList();
        if (completedNow.Count == 0) return;
        var open = await enrollments.OpenOfUserAsync(userId, ct);
        var courses = await catalog.GetCourseVersionsAsync([.. open.Select(e => e.CourseVersionId).Distinct()], ct);
        foreach (var enrollment in open)
            if (courses.TryGetValue(enrollment.CourseVersionId, out var course) && completedNow.Exists(p => course.Teaches(p.ContentId)))
                enrollment.CompleteWhenLessonsCompleted(course, await LessonsCompletedAsync(userId, course, completedNow, ct));
    }

    /// <summary>Zapis na kurs albo przeniesienie zapisu: zapis rozstrzyga ukończenie (lekcje ukończone wcześniej się liczą).</summary>
    public async Task NoteEnrollmentAsync(Enrollment enrollment, CourseFacts course, CancellationToken ct)
        => enrollment.CompleteWhenLessonsCompleted(course, await LessonsCompletedAsync(enrollment.UserId, course, [], ct));

    private async Task<IReadOnlyCollection<CompletedContent>> LessonsCompletedAsync(
        UserId userId, CourseFacts course, IReadOnlyCollection<ContentProgress> completedNow, CancellationToken ct)
    {
        var stored = await progresses.CompletedAmongAsync(userId, course.Completion.RequiredContents, ct);
        return [.. stored.Where(s => !completedNow.Any(p => p.ContentId == s.ContentId)), .. completedNow.Select(p => new CompletedContent(p.ContentId, p.CompletedAt!.Value))];
    }
}
