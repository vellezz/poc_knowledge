using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Ratings;

namespace Materials.Application.Features.Library.Ratings.RateContent;

/// <summary>
/// Sprawdza materiał w Katalogu i woła <see cref="ContentRating.Replace"/> albo zapisuje pierwszą ocenę
/// (<see cref="ContentRating.Submit"/>). Razem ze skutkiem zapisuje znacznik zdarzenia (<see cref="ProcessedClientEvent"/>).
/// </summary>
internal sealed class RateContentHandler(
    IProcessedClientEventRepository processed, IContentRatingRepository ratings, ICatalogFacts catalog, ICurrentUser user, IClock clock)
    : ICommandHandler<RateContent>
{
    public async Task<Result> Handle(RateContent command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var content = await catalog.GetContentAsync(command.ContentId, cancellationToken);
        if (content is null) return LibraryErrors.UnknownContent;
        if (!content.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        var rating = await ratings.FindAsync(userId, command.ContentId, cancellationToken);
        if (rating is not null) return rating.Replace(command.Rating, command.OccurredAt);
        ratings.Add(ContentRating.Submit(userId, command.ContentId, command.Rating, command.OccurredAt));
        return Result.Success();
    }
}
