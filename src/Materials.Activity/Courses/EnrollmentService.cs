using Materials.Activity.Entities;
using Materials.Activity.Ingest;
using Materials.Activity.Ports;
using Materials.Contracts;
using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Courses;

/// <summary>Otwarty (nieukończony) zapis użytkownika na kurs.</summary>
internal sealed record OpenEnrollment(Guid CourseId, Guid CourseVersionId);

/// <summary>
/// Zapisy na kursy i ukończenie kursu. Kurs jest ukończony, gdy użytkownik ukończył materiał każdej lekcji wersji,
/// na którą jest zapisany; <see cref="Enrollment.CompletedAt"/> ustawia warunkowa aktualizacja (<c>CompletedAt IS NULL</c>)
/// i tylko ona decyduje o jednym <see cref="CourseCompleted"/>.
/// </summary>
/// <remarks>
/// Kolejność blokad w transakcji zdarzenia: najpierw wiersze otwartych zapisów (<see cref="LockOpenAsync"/>, UPDLOCK,
/// w porządku klucza), potem wiersze stanu materiału. Dwa zdarzenia kończące różne lekcje tego samego kursu idą więc
/// po kolei: drugie czeka na zapis, zanim dotknie stanu swojej lekcji, i przy sprawdzeniu widzi zatwierdzone ukończenie
/// pierwszego. Bez tego oba mogłyby sprawdzić kurs jednocześnie, czekając wzajemnie na swoje wiersze stanu (zakleszczenie).
/// </remarks>
internal sealed class EnrollmentService(ActivityDbContext db, EventChecks facts)
{
    private bool? _hasOpen;

    /// <summary>
    /// Czy użytkownik ma jakikolwiek otwarty zapis (zapamiętane na czas żądania; po zapisie na kurs — tak). Służy tylko
    /// temu, by zdarzenia użytkownika bez zapisów nie pytały Katalogu o kursy; nieaktualne „nie” nie gubi ukończenia,
    /// bo po ukończeniu materiału zapisy są czytane ponownie (<see cref="CheckAfterContentCompletedAsync"/>).
    /// </summary>
    public async Task<bool> HasOpenAsync(string userId, CancellationToken ct)
        => _hasOpen ??= await db.Enrollments.AnyAsync(e => e.UserId == userId && e.CompletedAt == null, ct);

    /// <summary>Kursy zawierające materiał, których otwarte zapisy zdarzenie zablokuje na początku transakcji.</summary>
    public async Task<IReadOnlyList<Guid>> CoursesToLockAsync(string userId, Guid contentId, CancellationToken ct)
        => await HasOpenAsync(userId, ct) ? await facts.CoursesContainingAsync(contentId, ct) : [];

    /// <summary>
    /// Blokuje (UPDLOCK do końca transakcji) otwarte zapisy użytkownika na podane kursy i je zwraca. Zapis wstawiony
    /// przez niezatwierdzoną transakcję jest czekany, a nie pomijany.
    /// </summary>
    public async Task<IReadOnlyList<OpenEnrollment>> LockOpenAsync(string userId, IReadOnlyCollection<Guid> courseIds, CancellationToken ct)
    {
        if (courseIds.Count == 0)
            return [];

        var ids = courseIds.Distinct().ToList();
        // FORCESEEK: na małej tabeli (np. tuż po wdrożeniu) optymalizator wybrałby skan i blokował wiersze innych użytkowników.
        return await db.Enrollments
            .FromSql($"SELECT * FROM [activity].[enrol_enrollment] WITH (UPDLOCK, ROWLOCK, FORCESEEK) WHERE [enrol_user_id] = {userId} AND [enrol_completed_at] IS NULL")
            .AsNoTracking()
            .Where(e => ids.Contains(e.CourseId))
            .OrderBy(e => e.CourseId)
            .Select(e => new OpenEnrollment(e.CourseId, e.CourseVersionId))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Po ukończeniu materiału: sprawdza otwarte zapisy na kursy, których obecnie opublikowana wersja zawiera ten materiał.
    /// Zapisy czytane są ponownie (z blokadą), więc zapis zatwierdzony w trakcie zdarzenia też jest sprawdzony.
    /// </summary>
    public async Task CheckAfterContentCompletedAsync(string userId, Guid contentId, DateTimeOffset at, CancellationToken ct)
    {
        var courseIds = await facts.CoursesContainingAsync(contentId, ct);
        foreach (var enrollment in await LockOpenAsync(userId, courseIds, ct))
            await TryCompleteAsync(userId, enrollment, at, ct);
    }

    /// <summary>
    /// Kończy kurs, jeśli wszystkie lekcje wersji zapisu są ukończone; <c>true</c> tylko dla tej transakcji, która
    /// ustawiła <see cref="Enrollment.CompletedAt"/> (i dopisała <see cref="CourseCompleted"/> do outboxa).
    /// Wywołujący trzyma blokadę wiersza zapisu.
    /// </summary>
    public async Task<bool> TryCompleteAsync(string userId, OpenEnrollment enrollment, DateTimeOffset at, CancellationToken ct)
    {
        if (await facts.CourseVersionAsync(enrollment.CourseVersionId, ct) is not { } course)
            return false;

        var contentIds = course.Lessons.Select(l => l.ContentId).Distinct().ToList();
        if (contentIds.Count == 0)
            return false;

        // FORCESEEK po indeksie (użytkownik, materiał): skan (wybierany na małej tabeli) czekałby na zablokowane wiersze
        // stanu innych użytkowników, a ich transakcje — na nasze (zakleszczenie między użytkownikami).
        var completed = await db.UserContentStates
            .FromSql($"SELECT * FROM [activity].[ucsta_user_content_state] WITH (FORCESEEK) WHERE [ucsta_user_id] = {userId}")
            .CountAsync(s => contentIds.Contains(s.ContentId) && s.Status == UserContentStatus.Completed, ct);
        if (completed < contentIds.Count)
            return false;

        var courseId = enrollment.CourseId;
        var courseVersionId = enrollment.CourseVersionId;
        var updated = await db.Enrollments
            .Where(e => e.UserId == userId && e.CourseId == courseId && e.CourseVersionId == courseVersionId && e.CompletedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.CompletedAt, at), ct);
        if (updated == 0)
            return false;

        db.AddOutbox(new CourseCompleted(Guid.CreateVersion7(), at, userId, courseId, courseVersionId, course.Language));
        return true;
    }

    /// <summary>
    /// Zapis na kurs: nowy wiersz (i <see cref="CourseEnrolled"/>) albo przeniesienie istniejącego na wersję ze zdarzenia
    /// (bez zdarzenia, <see cref="Enrollment.EnrolledAt"/> zostaje). Potem sprawdzenie ukończenia — lekcje ukończone
    /// przed zapisem się liczą. Równoległe pierwsze zapisy: indeks unikalny i ponowienie zdarzenia (staje się przeniesieniem).
    /// </summary>
    public async Task EnrollAsync(string userId, CourseFacts course, DateTimeOffset at, CancellationToken ct)
    {
        var courseId = course.CourseId;
        var courseVersionId = course.CourseVersionId;
        var moved = await db.Enrollments
            .Where(e => e.UserId == userId && e.CourseId == courseId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.CourseVersionId, courseVersionId), ct);
        if (moved == 0)
        {
            db.Enrollments.Add(new Enrollment
            {
                Id = Guid.CreateVersion7(), UserId = userId, CourseId = courseId, CourseVersionId = courseVersionId, EnrolledAt = at,
            });
            db.AddOutbox(new CourseEnrolled(Guid.CreateVersion7(), at, userId, courseId, courseVersionId, course.Language));
            await db.SaveChangesAsync(ct);
        }

        _hasOpen = true;
        await TryCompleteAsync(userId, new OpenEnrollment(courseId, courseVersionId), at, ct);
    }

    /// <summary>Wersja kursu, na którą użytkownik jest zapisany, albo <c>null</c> (brak zapisu).</summary>
    public Task<Guid?> EnrolledVersionAsync(string userId, Guid courseId, CancellationToken ct)
        => db.Enrollments.AsNoTracking()
            .Where(e => e.UserId == userId && e.CourseId == courseId)
            .Select(e => (Guid?)e.CourseVersionId)
            .SingleOrDefaultAsync(ct);

    public Task SetLastLessonAsync(string userId, Guid courseId, Guid lessonId, CancellationToken ct)
        => db.Enrollments
            .Where(e => e.UserId == userId && e.CourseId == courseId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.LastLessonId, lessonId), ct);
}
