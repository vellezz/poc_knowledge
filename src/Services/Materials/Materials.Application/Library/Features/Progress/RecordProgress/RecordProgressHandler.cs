using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Library.Completion;
using Materials.Application.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Library.Features.Progress.RecordProgress;

/// <summary>
/// Sprawdza wersję w Katalogu, czyta zaliczone quizy (tylko odczyt) i woła <see cref="ContentProgress.Report"/>, które samo
/// rozstrzyga ukończenie materiału. Wyjątki od „jedna komenda, jeden agregat”, opisane: znacznik zdarzenia
/// (<see cref="ProcessedClientEvent"/>, idempotencja zdarzeń klienta) i jawny krok kursów po ukończeniu materiału
/// (<see cref="CourseCompletion"/>, ten sam request widzi <c>CourseCompleted</c>). Postęp jest czytany przed zaliczeniami:
/// zaliczenie zatwierdzone po odczycie postępu zmieniło już jego wiersz, więc ten zapis przegra na wersji wiersza i się powtórzy.
/// </summary>
internal sealed class RecordProgressHandler(
    IProcessedClientEventRepository processed, IContentProgressRepository progresses, IQuizCompletionRepository quizzes,
    ICatalogFacts catalog, CourseCompletion courses, ICurrentUser user, IClock clock)
    : ICommandHandler<RecordProgress>
{
    public async Task<Result> Handle(RecordProgress command, CancellationToken cancellationToken)
    {
        var userId = user.LibraryUserId();
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var version = await catalog.GetVersionAsync(command.VersionId, cancellationToken);
        if (version is null) return LibraryErrors.UnknownContent;
        if (version.ContentId != command.ContentId) return LibraryErrors.VersionOfAnotherContent;
        if (!version.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        var report = new ProgressReport(command.OccurredAt, clock.UtcNow, command.ProgressPercent, command.Position, command.TimeSpentSecDelta);
        var progress = await progresses.FindAsync(userId, command.ContentId, cancellationToken) ?? progresses.Add(ContentProgress.NotStarted(userId, command.ContentId));
        var passed = PassedQuizzes.Of(await quizzes.OfUserAsync(userId, cancellationToken));
        var result = progress.Report(version, report, passed);
        await courses.NoteContentCompletedAsync(progress, cancellationToken);
        return result;
    }
}
