using Materials.Activity.Application.Common;
using Materials.Activity.Application.Features.Ingest;
using Materials.Activity.Domain.CatalogView;
using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Enrollments;
using Materials.Activity.Domain.Progress;

namespace Materials.Activity.Application.Courses;

/// <summary>
/// Zapisy na kursy i ukończenie kursu (<see cref="CourseCompletionPolicy"/>): <see cref="Enrollment.CompletedAt"/> ustawia
/// warunkowa aktualizacja (<c>CompletedAt IS NULL</c>) i tylko ona decyduje o jednym <c>CourseCompleted</c>.
/// </summary>
/// <remarks>
/// Kolejność blokad w transakcji zdarzenia: najpierw wiersze wszystkich otwartych zapisów użytkownika
/// (<see cref="LockOpenAsync"/>), potem wiersze stanu materiału. Dwa zdarzenia kończące różne lekcje tego samego kursu idą
/// więc po kolei: drugie czeka na zapis, zanim dotknie stanu swojej lekcji, i przy sprawdzeniu widzi zatwierdzone ukończenie
/// pierwszego. Bez tego oba mogłyby sprawdzić kurs jednocześnie, czekając wzajemnie na swoje wiersze stanu (zakleszczenie).
/// </remarks>
internal sealed class EnrollmentService(
    IEnrollmentRepository enrollments, IContentProgressRepository progressStore, EventChecks facts, IActivityUnitOfWork unitOfWork)
{
    private bool? _hasOpen;

    /// <summary>
    /// Czy użytkownik ma jakikolwiek otwarty zapis (zapamiętane na czas żądania; po zapisie na kurs — tak). Służy tylko
    /// temu, by zdarzenia użytkownika bez zapisów nie blokowały ich na początku transakcji; nieaktualne „nie” nie gubi
    /// ukończenia, bo po ukończeniu materiału zapisy są czytane ponownie (<see cref="CheckAfterContentCompletedAsync"/>).
    /// </summary>
    public async Task<bool> HasOpenAsync(UserId userId, CancellationToken ct)
        => _hasOpen ??= await enrollments.HasOpenAsync(userId, ct);

    /// <summary>Blokuje (do końca transakcji) wszystkie otwarte zapisy użytkownika w porządku kursu i je zwraca.</summary>
    public Task<IReadOnlyList<Enrollment>> LockOpenAsync(UserId userId, CancellationToken ct) => enrollments.LockOpenAsync(userId, ct);

    /// <summary>
    /// Po ukończeniu materiału: sprawdza otwarte zapisy użytkownika, których wersja kursu (z faktów, jednym wywołaniem
    /// portu) ma lekcję z tym materiałem — niezależnie od tego, czy ta wersja jest jeszcze opublikowana. Zapis, którego
    /// wersja jest niedostępna (kurs usunięty), jest pomijany. Zapisy czytane są ponownie (z blokadą), więc zapis
    /// zatwierdzony w trakcie zdarzenia też jest sprawdzony.
    /// </summary>
    public async Task CheckAfterContentCompletedAsync(UserId userId, Guid contentId, DateTimeOffset at, CancellationToken ct)
    {
        var open = await enrollments.LockOpenAsync(userId, ct);
        if (open.Count == 0)
            return;

        var courses = await facts.CourseVersionsAsync([.. open.Select(e => e.CourseVersionId)], ct);
        foreach (var enrollment in open)
        {
            if (courses.TryGetValue(enrollment.CourseVersionId, out var course) && course.Teaches(contentId))
                await TryCompleteAsync(enrollment, at, ct);
        }
    }

    /// <summary>
    /// Kończy kurs, jeśli spełniona jest polityka wersji zapisu (liczba ukończonych materiałów lekcji — odczyt blokujący);
    /// <c>true</c> tylko dla tej transakcji, która ustawiła <see cref="Enrollment.CompletedAt"/>. Wywołujący trzyma blokadę
    /// wiersza zapisu.
    /// </summary>
    public async Task<bool> TryCompleteAsync(Enrollment enrollment, DateTimeOffset at, CancellationToken ct)
    {
        if (await facts.CourseVersionAsync(enrollment.CourseVersionId, ct) is not { } course)
            return false;

        var policy = course.Completion;
        if (!policy.CanComplete
            || !policy.IsSatisfiedBy(await progressStore.CountCompletedAsync(enrollment.UserId, policy.RequiredContents, ct))
            || !await enrollments.TryCompleteAsync(enrollment, at, ct))
        {
            return false;
        }

        enrollment.RecordCompleted(course, at);
        return true;
    }

    /// <summary>
    /// Zapis na kurs: nowy zapis (i <c>CourseEnrolled</c>) albo przeniesienie istniejącego na wersję ze zdarzenia
    /// (bez zdarzenia, data zapisu zostaje). Potem sprawdzenie ukończenia — lekcje ukończone przed zapisem się liczą.
    /// Równoległe pierwsze zapisy: indeks unikalny i ponowienie zdarzenia (staje się przeniesieniem).
    /// </summary>
    public async Task EnrollAsync(UserId userId, CourseFacts course, DateTimeOffset at, CancellationToken ct)
    {
        var enrollment = Enrollment.Enroll(userId, course, at);
        if (await enrollments.AddOrMoveAsync(enrollment, ct))
        {
            enrollment.RecordEnrolled(course);
            await unitOfWork.SaveChangesAsync(ct);
        }

        _hasOpen = true;
        await TryCompleteAsync(enrollment, at, ct);
    }

    /// <summary>Wersja kursu, na którą użytkownik jest zapisany, albo <c>null</c> (brak zapisu).</summary>
    public Task<Guid?> EnrolledVersionAsync(UserId userId, Guid courseId, CancellationToken ct)
        => enrollments.EnrolledVersionAsync(userId, courseId, ct);

    public Task SetLastLessonAsync(UserId userId, Guid courseId, Guid lessonId, CancellationToken ct)
        => enrollments.SetLastLessonAsync(userId, courseId, lessonId, ct);
}
