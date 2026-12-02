using Materials.Application.BuildingBlocks;
using Materials.Application.Library.Ports;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Progress.Events;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Library.Completion;

/// <summary>
/// Po każdym przyjętym zdarzeniu postępu (<see cref="ProgressRecorded"/>) sprawdza warunek ukończenia wersji zdarzenia
/// (<see cref="ContentProgress.CompleteWhenSatisfied"/>), także gdy wymagany quiz zaliczono, zanim użytkownik otworzył materiał.
/// </summary>
/// <remarks>
/// Reakcja w tej samej transakcji, po zapisie postępu: zaliczenia quizów czyta blokująco, więc zaliczenie zapisywane właśnie
/// równolegle jest czekane. Druga strona (<see cref="CompleteContentsRequiringPassedQuiz"/>) czyta postęp tak samo po zapisie
/// zaliczenia — z dwóch transakcji przynajmniej jedna widzi zmianę drugiej, a wersja wiersza postępu przepuszcza jedno ukończenie.
/// </remarks>
internal sealed class CompleteContentAfterProgress(IContentProgressRepository progresses, IQuizCompletionRepository quizzes, ICatalogFacts catalog)
    : IDomainEventHandler<ProgressRecorded>
{
    public async Task HandleAsync(ProgressRecorded recorded, CancellationToken ct)
    {
        var version = await catalog.GetVersionAsync(recorded.VersionId, ct);
        var progress = await progresses.FindAsync(recorded.UserId, recorded.ContentId, ct);
        if (version is null || progress is null) return;
        var passedQuizzes = await quizzes.CountPassedAsync(recorded.UserId, version.Completion.RequiredQuizzes, ct);
        progress.CompleteWhenSatisfied(version, passedQuizzes, recorded.OccurredAt);
    }
}
