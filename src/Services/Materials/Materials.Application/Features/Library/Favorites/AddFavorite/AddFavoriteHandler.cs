using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.Favorites;
using MediatR;

namespace Materials.Application.Features.Library.Favorites.AddFavorite;

internal sealed class AddFavoriteHandler(
    IFavoriteRepository favorites, ICatalogFacts catalog, ICurrentUser user)
    : IRequestHandler<AddFavoriteCommand, Result>
{
    public async Task<Result> Handle(AddFavoriteCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        var content = await catalog.GetContentAsync(command.ContentId, cancellationToken);
        if (content is null) return LibraryErrors.UnknownContent;
        if (!content.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        if (await favorites.FindAsync(userId, FavoriteKind.Content, command.ContentId, cancellationToken) is not null) return Result.Success();
        favorites.Add(Favorite.Add(userId, FavoriteKind.Content, command.ContentId, command.OccurredAt));
        return Result.Success();
    }
}
