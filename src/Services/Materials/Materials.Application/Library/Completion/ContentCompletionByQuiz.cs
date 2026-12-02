using Materials.Application.Library.Ports;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Library.Completion;

/// <summary>
/// Drugi krok zapisu nowego zaliczenia quizu — wołany jawnie w handlerze, w tej samej transakcji (opisany wyjątek od „jedna
/// komenda, jeden agregat”): nieukończone materiały użytkownika, których wersja najpóźniejszego zdarzenia wymaga tego quizu,
/// rozstrzygają ukończenie (<see cref="ContentProgress.NoteQuizPassed"/>), a ukończone przechodzą do kroku kursów. Fakty
/// wszystkich wersji — jednym wywołaniem portu; wersja niedostępna (np. materiał usunięty) jest pomijana.
/// </summary>
/// <remarks>
/// Odnotowanie zmienia wiersz postępu (liczba zaliczonych wymaganych quizów), więc równoległe zdarzenie postępu albo inne
/// zaliczenie tego użytkownika przegra albo wygra na wersji wiersza. Postęp jest czytany przed pozostałymi zaliczeniami:
/// zaliczenie zatwierdzone później zmieniło już wiersz postępu, więc ten zapis przegra i się powtórzy.
/// </remarks>
internal sealed class ContentCompletionByQuiz(
    IContentProgressRepository progresses, IQuizCompletionRepository quizzes, ICatalogFacts catalog, CourseCompletion courses)
{
    public async Task NoteQuizPassedAsync(QuizCompletion completion, CancellationToken ct)
    {
        var unfinished = await progresses.UnfinishedOfUserAsync(completion.UserId, ct);
        var passed = PassedQuizzes.Of([.. await quizzes.OfUserAsync(completion.UserId, ct), completion]);
        var versions = await catalog.GetVersionsAsync([.. unfinished.Select(p => p.LastVersionId).Distinct()], ct);
        foreach (var progress in unfinished.Where(p => versions.TryGetValue(p.LastVersionId, out var v) && v.RequiredQuizIds.Contains(completion.QuizId)))
        {
            progress.NoteQuizPassed(versions[progress.LastVersionId], passed);
            await courses.NoteContentCompletedAsync(progress, ct);
        }
    }
}
