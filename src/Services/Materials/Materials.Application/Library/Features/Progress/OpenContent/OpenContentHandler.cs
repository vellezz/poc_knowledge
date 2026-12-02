using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Library.Features.Progress.OpenContent;

/// <summary>
/// Sprawdza wersję w Katalogu i woła <see cref="ContentProgress.Open"/> albo zaczyna postęp
/// (<see cref="ContentProgress.StartWithOpening"/>). Razem ze skutkiem zapisuje znacznik zdarzenia
/// (<see cref="ProcessedClientEvent"/>) — wyjątek od „jedna komenda, jeden agregat”, na którym stoi idempotencja zdarzeń klienta.
/// </summary>
internal sealed class OpenContentHandler(
    IProcessedClientEventRepository processed, IContentProgressRepository progresses, ICatalogFacts catalog, ICurrentUser user, IClock clock)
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
        var progress = await progresses.FindAsync(userId, command.ContentId, cancellationToken);
        if (progress is not null) return progress.Open(version, command.OccurredAt);
        progresses.Add(ContentProgress.StartWithOpening(userId, version, command.OccurredAt));
        return Result.Success();
    }
}
