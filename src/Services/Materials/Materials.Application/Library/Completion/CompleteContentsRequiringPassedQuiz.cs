using Materials.Application.BuildingBlocks;
using Materials.Application.Library.Ports;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Quizzes.Events;

namespace Materials.Application.Library.Completion;

/// <summary>
/// Po pierwszym zaliczeniu quizu (<see cref="QuizPassed"/>) sprawdza ukończenie nieukończonych materiałów użytkownika, których
/// wersja najpóźniejszego zdarzenia wymaga tego quizu (<see cref="ContentProgress.CompleteWhenSatisfied"/>, czas zaliczenia).
/// Wersja niedostępna (np. materiał usunięty) jest pomijana. Fakty wszystkich wersji — jednym wywołaniem portu.
/// </summary>
/// <remarks>Postęp czyta blokująco, po zapisie zaliczenia (para z <see cref="CompleteContentAfterProgress"/>).</remarks>
internal sealed class CompleteContentsRequiringPassedQuiz(
    IContentProgressRepository progresses, IQuizCompletionRepository quizzes, ICatalogFacts catalog)
    : IDomainEventHandler<QuizPassed>
{
    public async Task HandleAsync(QuizPassed passed, CancellationToken ct)
    {
        var unfinished = await progresses.UnfinishedOfUserAsync(passed.UserId, ct);
        var versions = await catalog.GetVersionsAsync([.. unfinished.Select(p => p.LastVersionId).Distinct()], ct);
        foreach (var progress in unfinished)
        {
            if (!versions.TryGetValue(progress.LastVersionId, out var version) || !version.RequiredQuizIds.Contains(passed.QuizId)) continue;
            var passedQuizzes = await quizzes.CountPassedAsync(passed.UserId, version.Completion.RequiredQuizzes, ct);
            progress.CompleteWhenSatisfied(version, passedQuizzes, passed.OccurredAt);
        }
    }
}
