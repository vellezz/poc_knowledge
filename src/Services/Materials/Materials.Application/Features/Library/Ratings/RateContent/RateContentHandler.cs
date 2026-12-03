using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Ratings;
using MediatR;

namespace Materials.Application.Features.Library.Ratings.RateContent;

internal sealed class RateContentHandler(
    IProcessedClientEventRepository processed, IContentRatingRepository ratings, ICatalogFacts catalog, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RateContentCommand, Result>
{
    public async Task<Result> Handle(RateContentCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var content = await catalog.GetContentAsync(command.ContentId, cancellationToken);
        if (content is null) return LibraryErrors.UnknownContent;
        if (!content.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.GetUtcNow()));
        var rating = await ratings.FindAsync(userId, command.ContentId, cancellationToken);
        if (rating is not null) return rating.Replace(command.Rating, command.OccurredAt);
        if (!ContentRating.Submit(userId, command.ContentId, command.Rating, command.OccurredAt).TryGetValue(out var submitted, out var invalid)) return invalid;
        ratings.Add(submitted);
        return Result.Success();
    }
}
