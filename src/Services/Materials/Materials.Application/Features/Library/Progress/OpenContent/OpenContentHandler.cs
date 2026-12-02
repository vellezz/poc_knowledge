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

namespace Materials.Application.Features.Library.Progress.OpenContent;

/// <summary>
/// Sprawdza wersję w Katalogu, dotyka wiersza <see cref="Learner"/> użytkownika, czyta zaliczone wymagane quizy (tylko odczyt)
/// i woła <see cref="ContentProgress.Open"/>, które samo rozstrzyga ukończenie (np. quiz zaliczony, zanim użytkownik otworzył
/// materiał). Wyjątki od „jedna komenda, jeden agregat”, opisane: znacznik zdarzenia, wiersz szeregujący i jawny krok kursów
/// (<see cref="CourseCompletion"/>).
/// </summary>
internal sealed class OpenContentHandler(
    IProcessedClientEventRepository processed, ILearnerRepository learners, IContentProgressRepository progresses,
    IQuizCompletionRepository quizzes, ICatalogFacts catalog, CourseCompletion courses, ICurrentUser user, IClock clock)
    : ICommandHandler<OpenContent>
{
    public async Task<Result> Handle(OpenContent command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var version = await catalog.GetVersionAsync(command.VersionId, cancellationToken);
        if (version is null) return LibraryErrors.UnknownContent;
        if (version.ContentId != command.ContentId) return LibraryErrors.VersionOfAnotherContent;
        if (!version.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        (await learners.GetForUpdateAsync(userId, cancellationToken)).Touch(clock.UtcNow);
        var progress = await progresses.FindAsync(userId, command.ContentId, cancellationToken) ?? progresses.Add(ContentProgress.NotStarted(userId, command.ContentId));
        var passed = PassedQuizzes.Of(await quizzes.PassedAmongAsync(userId, version.RequiredQuizIds, cancellationToken));
        var result = progress.Open(version, ProgressReport.Opening(command.OccurredAt, clock.UtcNow), passed);
        await courses.NoteContentsCompletedAsync(userId, [progress], cancellationToken);
        return result;
    }
}
