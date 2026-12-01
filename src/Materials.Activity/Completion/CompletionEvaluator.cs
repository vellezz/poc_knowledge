using Materials.Activity.Courses;
using Materials.Activity.Entities;
using Materials.Activity.Ports;
using Materials.Contracts;
using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Completion;

/// <summary>
/// Ukończenie materiału wg warunków wersji (<see cref="VersionFacts"/>): wszystkie ustawione warunki muszą być spełnione —
/// próg czytania (<c>ProgressPercent ≥ CompletionPercent</c> i, jeśli ustawiony, <c>TimeSpentSec ≥ CompletionMinSec</c>;
/// sumy użytkownika dla materiału, ze wszystkich języków) oraz zaliczenie każdego wymaganego quizu. Wersja bez żadnego
/// warunku nigdy się nie kończy.
/// </summary>
/// <remarks>
/// Przejście to jedno warunkowe polecenie <c>UPDATE … WHERE Status &lt;&gt; 'completed' AND &lt;warunki&gt;</c>: blokuje wiersz
/// stanu i sprawdza warunki na wartościach zatwierdzonych, więc z dwóch równoległych transakcji zmienia wiersz tylko
/// pierwsza, a druga (po jej zatwierdzeniu) widzi <c>completed</c> i nic nie zmienia. Zdarzenie
/// <see cref="ContentCompleted"/> powstaje wyłącznie, gdy polecenie zmieniło wiersz. Wywołujący działa w transakcji,
/// w której zapisuje outbox; stan materiału musi już być zapisany w bazie.
/// </remarks>
internal sealed class CompletionEvaluator(ActivityDbContext db, EnrollmentService enrollments)
{
    /// <param name="at">Czas zdarzenia (przycięty czas klienta albo czas zaliczenia quizu): <c>CompletedAt</c> i <c>OccurredAt</c>.</param>
    /// <returns><c>true</c>, gdy to wywołanie ukończyło materiał.</returns>
    public async Task<bool> EvaluateAsync(string userId, VersionFacts version, DateTimeOffset at, CancellationToken ct)
    {
        var percent = version.CompletionPercent;
        var minSec = version.CompletionMinSec;
        var quizzes = version.RequiredQuizIds.Distinct().ToArray();
        if (percent is null && minSec is null && quizzes.Length == 0)
            return false;

        // Aktualizacja po kluczu głównym, nie po indeksie (użytkownik, materiał): transakcja zdarzenia trzyma już blokadę X
        // wiersza, a ponowne szukanie w indeksie unikalnym czekałoby na blokadę U klucza indeksu, którą trzyma równoległe
        // zdarzenie czekające na nasz wiersz (zakleszczenie). Odczyt identyfikatora (S, pokryty indeksem) jest z U zgodny.
        var contentId = version.ContentId;
        var stateId = await db.UserContentStates
            .Where(s => s.UserId == userId && s.ContentId == contentId)
            .Select(s => (Guid?)s.Id)
            .SingleOrDefaultAsync(ct);
        if (stateId is not { } id)
            return false;

        var candidate = db.UserContentStates.Where(s => s.Id == id && s.Status != UserContentStatus.Completed);
        if (percent is { } p)
            candidate = candidate.Where(s => s.ProgressPercent >= p);
        if (minSec is { } m)
            candidate = candidate.Where(s => s.TimeSpentSec >= m);
        if (quizzes.Length > 0)
        {
            var required = quizzes.Length;
            candidate = candidate.Where(s => db.UserQuizCompletions.Count(q => q.UserId == userId && quizzes.Contains(q.QuizId)) == required);
        }

        var updated = await candidate.ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, UserContentStatus.Completed)
            .SetProperty(x => x.CompletedAt, at), ct);
        if (updated == 0)
            return false;

        db.AddOutbox(new ContentCompleted(Guid.CreateVersion7(), at, userId, contentId, version.VersionId, version.Language));
        await enrollments.CheckAfterContentCompletedAsync(userId, contentId, at, ct);
        return true;
    }
}
