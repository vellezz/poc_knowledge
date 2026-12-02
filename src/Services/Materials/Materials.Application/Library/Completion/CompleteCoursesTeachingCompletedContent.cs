using Materials.Application.BuildingBlocks;
using Materials.Application.Library.Ports;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Progress.Events;

namespace Materials.Application.Library.Completion;

/// <summary>
/// Po ukończeniu materiału (<see cref="ContentCompleted"/>) sprawdza otwarte zapisy użytkownika, których wersja kursu ma lekcję
/// z tym materiałem — niezależnie od tego, czy ta wersja jest jeszcze opublikowana (<see cref="Enrollment.CompleteWhenSatisfied"/>).
/// Zapis, którego wersja jest niedostępna (kurs usunięty), jest pomijany. Fakty wszystkich wersji — jednym wywołaniem portu.
/// </summary>
/// <remarks>
/// Zapisy i ukończenia lekcji czyta blokująco, po zapisie ukończenia materiału. Zapis na kurs sprawdza ukończenia tak samo po
/// swoim zapisie (<see cref="CompleteCourseOfChangedEnrollment"/>), a dwa materiały kończące różne lekcje — nawzajem swoje
/// ukończenia: przynajmniej jedna transakcja widzi drugą (albo baza wybiera ofiarę zakleszczenia, którą potok wykonuje ponownie),
/// a wersja wiersza zapisu przepuszcza jedno ukończenie kursu.
/// </remarks>
internal sealed class CompleteCoursesTeachingCompletedContent(
    IEnrollmentRepository enrollments, IContentProgressRepository progresses, ICatalogFacts catalog)
    : IDomainEventHandler<ContentCompleted>
{
    public async Task HandleAsync(ContentCompleted completed, CancellationToken ct)
    {
        var open = await enrollments.OpenOfUserAsync(completed.UserId, ct);
        var courses = await catalog.GetCourseVersionsAsync([.. open.Select(e => e.CourseVersionId).Distinct()], ct);
        foreach (var enrollment in open)
        {
            if (!courses.TryGetValue(enrollment.CourseVersionId, out var course) || !course.Teaches(completed.ContentId)) continue;
            var completedLessonContents = await progresses.CountCompletedAsync(completed.UserId, course.Completion.RequiredContents, ct);
            enrollment.CompleteWhenSatisfied(course, completedLessonContents, completed.OccurredAt);
        }
    }
}
