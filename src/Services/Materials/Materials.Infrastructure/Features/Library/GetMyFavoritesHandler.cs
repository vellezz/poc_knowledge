using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyFavorites;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library;

/// <summary>Ulubione użytkownika żądania od najnowszego dodania, tylko materiały widoczne teraz (<see cref="MyContentListing"/>).</summary>
internal sealed class GetMyFavoritesHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, MyContentListing listing)
    : IRequestHandler<GetMyFavorites, Result<MyContentPage>>
{
    public async Task<Result<MyContentPage>> Handle(GetMyFavorites query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!MyContentListing.Parse(query.Limit, MyContentListing.DefaultLimit, query.Cursor, MyContentListing.FavoritesCursor).TryGetValue(out var list, out var invalidList)) return invalidList;
        return await listing.PageAsync(reader, userId.Value, list.After, list.Limit, MyContentListing.FavoritesCursor,
            (position, take) => activity.FavoritesAsync(userId.Value, position, take, cancellationToken), cancellationToken);
    }
}
