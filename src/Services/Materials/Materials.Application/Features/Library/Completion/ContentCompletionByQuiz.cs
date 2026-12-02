using Materials.Application.Features.Library.Ports;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Features.Library.Completion;

/// <summary>
/// Drugi krok zapisu nowego zaliczenia quizu — wołany jawnie w handlerze, w tej samej transakcji (opisany wyjątek od „jedna
/// komenda, jeden agregat”): nieukończone materiały użytkownika, których wersja najpóźniejszego zdarzenia wymaga tego quizu,
/// rozstrzygają ukończenie (<see cref="ContentProgress.NoteQuizPassed"/>), a ukończone przechodzą do kroku kursów. Fakty
/// wszystkich wersji — jednym wywołaniem portu; wersja niedostępna (np. materiał usunięty) jest pomijana. Wołający dotknął już
/// wiersza <c>Learner</c> użytkownika (szeregowanie z równoległym postępem).
/// </summary>
internal sealed class ContentCompletionByQuiz(
    IContentProgressRepository progresses, IQuizCompletionRepository quizzes, ICatalogFacts catalog, CourseCompletion courses)
{
    public async Task NoteQuizPassedAsync(QuizCompletion completion, CancellationToken ct)
    {
        var unfinished = await progresses.UnfinishedOfUserAsync(completion.UserId, ct);
        var versions = await catalog.GetVersionsAsync([.. unfinished.Select(p => p.LastVersionId).Distinct()], ct);
        var requiring = unfinished.Where(p => versions.TryGetValue(p.LastVersionId, out var v) && v.RequiredQuizIds.Contains(completion.QuizId)).ToList();
        var required = requiring.SelectMany(p => versions[p.LastVersionId].RequiredQuizIds).Distinct().ToList();
        var passed = PassedQuizzes.Of([.. await quizzes.PassedAmongAsync(completion.UserId, required, ct), completion]);
        requiring.ForEach(progress => progress.NoteQuizPassed(versions[progress.LastVersionId], passed));
        await courses.NoteContentsCompletedAsync(completion.UserId, requiring, ct);
    }
}
