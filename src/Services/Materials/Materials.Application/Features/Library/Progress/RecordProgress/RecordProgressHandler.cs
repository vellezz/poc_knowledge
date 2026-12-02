using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Completion;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Features.Library.Progress.RecordProgress;

/// <summary>
/// Sprawdza wersję w Katalogu, dotyka wiersza <see cref="Learner"/> użytkownika (szeregowanie rozstrzygnięć o ukończeniu),
/// czyta zaliczone wymagane quizy (tylko odczyt) i woła <see cref="ContentProgress.Report"/>, które samo rozstrzyga ukończenie
/// materiału. Wyjątki od „jedna komenda, jeden agregat”, opisane: znacznik zdarzenia (<see cref="ProcessedClientEvent"/>),
/// wiersz szeregujący i jawny krok kursów po ukończeniu materiału (<see cref="CourseCompletion"/>, ten sam request widzi
/// <c>CourseCompleted</c>).
/// </summary>
internal sealed class RecordProgressHandler(
    IProcessedClientEventRepository processed, ILearnerRepository learners, IContentProgressRepository progresses,
    IQuizCompletionRepository quizzes, ICatalogFacts catalog, CourseCompletion courses, ICurrentUser user, IClock clock)
    : ICommandHandler<RecordProgress>
{
    public async Task<Result> Handle(RecordProgress command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var version = await catalog.GetVersionAsync(command.VersionId, cancellationToken);
        if (version is null) return LibraryErrors.UnknownContent;
        if (version.ContentId != command.ContentId) return LibraryErrors.VersionOfAnotherContent;
        if (!version.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        (await learners.GetForUpdateAsync(userId, cancellationToken)).Touch(clock.UtcNow);
        var report = new ProgressReport(command.OccurredAt, clock.UtcNow, command.ProgressPercent, command.Position, command.TimeSpentSecDelta);
        var progress = await progresses.FindAsync(userId, command.ContentId, cancellationToken) ?? progresses.Add(ContentProgress.NotStarted(userId, command.ContentId));
        var passed = PassedQuizzes.Of(await quizzes.PassedAmongAsync(userId, version.RequiredQuizIds, cancellationToken));
        var result = progress.Report(version, report, passed);
        await courses.NoteContentsCompletedAsync(userId, [progress], cancellationToken);
        return result;
    }
}
