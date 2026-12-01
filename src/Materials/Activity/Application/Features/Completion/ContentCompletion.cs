using Materials.Activity.Application.Courses;
using Materials.Activity.Domain.CatalogView;
using Materials.Activity.Domain.Progress;
using Materials.Activity.Domain.Quizzes;

namespace Materials.Activity.Application.Features.Completion;

/// <summary>
/// Ukończenie materiału wg <see cref="CompletionPolicy"/> wersji. Zaliczenie wymaganych quizów jest sprawdzane blokującym
/// odczytem przed przejściem; samo przejście to jedno warunkowe <c>UPDATE</c> wiersza stanu z progiem czytania polityki:
/// blokuje wiersz i sprawdza warunki na wartościach zatwierdzonych, więc z dwóch równoległych transakcji zmienia wiersz
/// tylko pierwsza, a druga (po jej zatwierdzeniu) widzi <c>completed</c> i nic nie zmienia. <c>ContentCompleted</c>
/// powstaje wyłącznie, gdy polecenie zmieniło wiersz. Wywołujący działa w transakcji zdarzenia; stan materiału musi już
/// być zapisany w bazie.
/// </summary>
internal sealed class ContentCompletion(IContentProgressRepository progressStore, IQuizCompletionRepository quizzes, EnrollmentService enrollments)
{
    /// <param name="at">Czas zdarzenia (przycięty czas klienta albo czas zaliczenia quizu): <c>CompletedAt</c> i <c>OccurredAt</c>.</param>
    /// <returns><c>true</c>, gdy to wywołanie ukończyło materiał.</returns>
    public async Task<bool> EvaluateAsync(ContentProgress progress, VersionFacts version, DateTimeOffset at, CancellationToken ct)
    {
        var policy = version.Completion;
        if (!policy.CanComplete)
            return false;

        if (policy.RequiredQuizzes.Count > 0
            && !policy.QuizzesSatisfied(await quizzes.CountPassedAsync(progress.UserId, policy.RequiredQuizzes, ct)))
        {
            return false;
        }

        if (!await progressStore.TryCompleteAsync(progress, policy, at, ct))
            return false;

        progress.RecordCompletion(version, at);
        await enrollments.CheckAfterContentCompletedAsync(progress.UserId, progress.ContentId, at, ct);
        return true;
    }
}
