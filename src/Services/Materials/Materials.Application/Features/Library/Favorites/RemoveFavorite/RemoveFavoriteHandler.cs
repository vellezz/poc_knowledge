using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Favorites;
using MediatR;

namespace Materials.Application.Features.Library.Favorites.RemoveFavorite;

internal sealed class RemoveFavoriteHandler(IFavoriteRepository favorites, ICurrentUser user)
    : IRequestHandler<RemoveFavoriteCommand, Result>
{
    public async Task<Result> Handle(RemoveFavoriteCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        var favorite = await favorites.FindAsync(userId, command.Kind, command.SubjectId, cancellationToken);
        if (favorite is null) return Result.Success();
        favorites.Remove(favorite);
        return Result.Success();
    }
}
