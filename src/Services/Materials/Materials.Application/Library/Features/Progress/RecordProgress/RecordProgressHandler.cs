using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Library.Features.Progress.RecordProgress;

/// <summary>
/// Sprawdza wersję w Katalogu i woła <see cref="ContentProgress.Report"/> albo zaczyna postęp
/// (<see cref="ContentProgress.StartWithReport"/>). Razem ze skutkiem zapisuje znacznik zdarzenia
/// (<see cref="ProcessedClientEvent"/>) — wyjątek od „jedna komenda, jeden agregat”, na którym stoi idempotencja zdarzeń klienta.
/// </summary>
internal sealed class RecordProgressHandler(
    IProcessedClientEventRepository processed, IContentProgressRepository progresses, ICatalogFacts catalog, ICurrentUser user, IClock clock)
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
        var report = new ProgressReport(command.OccurredAt, command.ProgressPercent, command.Position, command.TimeSpentSecDelta);
        var progress = await progresses.FindAsync(userId, command.ContentId, cancellationToken);
        if (progress is not null) return progress.Report(version, report);
        progresses.Add(ContentProgress.StartWithReport(userId, version, report));
        return Result.Success();
    }
}
