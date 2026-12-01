using Materials.Activity.Application.Courses;
using Materials.Activity.Application.Ports;
using Materials.Activity.Domain.Model;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Contracts;
using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Application.Completion;

/// <summary>
/// Ukończenie materiału wg warunków wersji (<see cref="VersionFacts"/>): wszystkie ustawione warunki muszą być spełnione —
/// próg czytania oraz zaliczenie każdego wymaganego quizu. Próg czytania istnieje tylko, gdy ustawiony jest
/// <c>CompletionPercent</c>: <c>ProgressPercent ≥ CompletionPercent</c> i, jeśli ustawiony, <c>TimeSpentSec ≥
/// CompletionMinSec</c> (sumy użytkownika dla materiału, ze wszystkich języków); sam <c>CompletionMinSec</c> nie jest
/// warunkiem. Wersja bez procentu i bez wymaganych quizów nigdy się nie kończy.
/// </summary>
/// <remarks>
/// Zaliczenie wymaganych quizów jest sprawdzane blokującym odczytem przed przejściem. Samo przejście to jedno warunkowe
/// polecenie <c>UPDATE … WHERE Status &lt;&gt; 'completed' AND &lt;próg czytania&gt;</c>: blokuje wiersz stanu i sprawdza
/// warunki na wartościach zatwierdzonych, więc z dwóch równoległych transakcji zmienia wiersz tylko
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
        var minSec = percent is null ? null : version.CompletionMinSec; // czas jest częścią progu czytania, nie warunkiem
        var quizzes = version.RequiredQuizIds.Distinct().ToArray();
        if (percent is null && quizzes.Length == 0)
            return false;

        // Zaliczone quizy czytane blokująco (READCOMMITTEDLOCK): zaliczenie zatwierdzane równolegle jest czekane, nie
        // pomijane w starszej wersji — gwarancja nie zależy od opcji READ_COMMITTED_SNAPSHOT bazy.
        if (quizzes.Length > 0)
        {
            var passed = await db.UserQuizCompletions
                .FromSql($"SELECT * FROM [activity].[uqcom_user_quiz_completion] WITH (FORCESEEK, READCOMMITTEDLOCK) WHERE [uqcom_user_id] = {userId}")
                .CountAsync(q => quizzes.Contains(q.QuizId), ct);
            if (passed < quizzes.Length)
                return false;
        }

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
