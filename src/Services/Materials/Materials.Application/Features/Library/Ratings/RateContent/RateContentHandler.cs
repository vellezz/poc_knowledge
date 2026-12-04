using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.Ratings;
using MediatR;

namespace Materials.Application.Features.Library.Ratings.RateContent;

internal sealed class RateContentHandler(
    IContentRatingRepository ratings, ICatalogFacts catalog, ICurrentUser user)
    : IRequestHandler<RateContentCommand, Result>
{
    public async Task<Result> Handle(RateContentCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        var content = await catalog.GetContentAsync(command.ContentId, cancellationToken);
        if (content is null) return LibraryErrors.UnknownContent;
        if (!content.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        var rating = await ratings.FindAsync(userId, command.ContentId, cancellationToken);
        if (rating is not null) return rating.Replace(command.Rating, command.OccurredAt);
        if (!ContentRating.Submit(userId, command.ContentId, command.Rating, command.OccurredAt).TryGetValue(out var submitted, out var invalid)) return invalid;
        ratings.Add(submitted);
        return Result.Success();
    }
}
