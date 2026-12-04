using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyFavorites;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Library.Favorites;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library.MyLibrary.GetMyFavorites;

internal sealed class GetMyFavoritesHandler(
    ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, ContentSummaryReader contents, CourseSummaryReader courses)
    : IRequestHandler<GetMyFavoritesQuery, Result<Page<MyFavoriteItem>>>
{
    public async Task<Result<Page<MyFavoriteItem>>> Handle(GetMyFavoritesQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!PageRequest<ActivityKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var rows = await activity.FavoritesAsync(userId, reader, page.After, page.Limit + 1, cancellationToken);
        var shown = rows.Take(page.Limit).ToList();
        var contentSummaries = await contents.ByIdsAsync([.. shown.Where(r => r.Kind == FavoriteKind.Content).Select(r => r.SubjectId)], reader, cancellationToken);
        var courseSummaries = await courses.ByIdsAsync([.. shown.Where(r => r.Kind == FavoriteKind.Course).Select(r => r.SubjectId)], reader, cancellationToken);
        var states = await activity.StatesAsync(userId, [.. contentSummaries.Keys], reader.Language, cancellationToken);
        // A favourite withdrawn between the two reads has no summary any more and is left out.
        var items = shown.Where(r => contentSummaries.ContainsKey(r.SubjectId) || courseSummaries.ContainsKey(r.SubjectId))
            .Select(r => r.Kind == FavoriteKind.Course
                ? new MyFavoriteItem(EnumText.ToText(SubjectKind.Course), null, null, courseSummaries[r.SubjectId])
                : new MyFavoriteItem(EnumText.ToText(SubjectKind.Content), contentSummaries[r.SubjectId], states[r.SubjectId], null))
            .ToList();
        return new Page<MyFavoriteItem>(items, page.NextCursor(rows, r => r.Key));
    }
}
