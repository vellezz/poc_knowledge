using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyFavorites;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library.MyLibrary.GetMyFavorites;

internal sealed class GetMyFavoritesHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, MyContentListing listing)
    : IRequestHandler<GetMyFavoritesQuery, Result<Page<MyContentItem>>>
{
    public async Task<Result<Page<MyContentItem>>> Handle(GetMyFavoritesQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!PageRequest<ActivityKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var rows = await activity.FavoritesAsync(userId, reader, page.After, page.Limit + 1, cancellationToken);
        return await listing.PageAsync(reader, userId, page, rows, cancellationToken);
    }
}
