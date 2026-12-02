using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Favorites;
using MediatR;

namespace Materials.Application.Features.Library.Favorites.RemoveFavorite;

internal sealed class RemoveFavoriteHandler(IProcessedClientEventRepository processed, IFavoriteRepository favorites, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RemoveFavoriteCommand, Result>
{
    public async Task<Result> Handle(RemoveFavoriteCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.GetUtcNow()));
        var favorite = await favorites.FindAsync(userId, command.ContentId, cancellationToken);
        if (favorite is null) return Result.Success();
        favorites.Remove(favorite);
        return Result.Success();
    }
}
