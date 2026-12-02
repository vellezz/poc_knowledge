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

namespace Materials.Application.Library.Features.Progress.OpenContent;

/// <summary>
/// Sprawdza wersję w Katalogu, czyta zaliczone quizy (tylko odczyt) i woła <see cref="ContentProgress.Open"/>, które samo
/// rozstrzyga ukończenie (np. quiz zaliczony, zanim użytkownik otworzył materiał). Wyjątki od „jedna komenda, jeden agregat”,
/// opisane: znacznik zdarzenia (<see cref="ProcessedClientEvent"/>) i jawny krok kursów (<see cref="CourseCompletion"/>).
/// Postęp jest czytany przed zaliczeniami (jak w <c>RecordProgressHandler</c>).
/// </summary>
internal sealed class OpenContentHandler(
    IProcessedClientEventRepository processed, IContentProgressRepository progresses, IQuizCompletionRepository quizzes,
    ICatalogFacts catalog, CourseCompletion courses, ICurrentUser user, IClock clock)
    : ICommandHandler<OpenContent>
{
    public async Task<Result> Handle(OpenContent command, CancellationToken cancellationToken)
    {
        var userId = user.LibraryUserId();
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var version = await catalog.GetVersionAsync(command.VersionId, cancellationToken);
        if (version is null) return LibraryErrors.UnknownContent;
        if (version.ContentId != command.ContentId) return LibraryErrors.VersionOfAnotherContent;
        if (!version.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        var progress = await progresses.FindAsync(userId, command.ContentId, cancellationToken) ?? progresses.Add(ContentProgress.NotStarted(userId, command.ContentId));
        var passed = PassedQuizzes.Of(await quizzes.OfUserAsync(userId, cancellationToken));
        var result = progress.Open(version, ProgressReport.Opening(command.OccurredAt, clock.UtcNow), passed);
        await courses.NoteContentCompletedAsync(progress, cancellationToken);
        return result;
    }
}
