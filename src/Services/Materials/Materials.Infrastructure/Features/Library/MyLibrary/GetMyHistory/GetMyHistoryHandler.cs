using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Common;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyHistory;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library.MyLibrary.GetMyHistory;

internal sealed class GetMyHistoryHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, MyContentListing listing)
    : IRequestHandler<GetMyHistoryQuery, Result<MyContentPage>>
{
    public async Task<Result<MyContentPage>> Handle(GetMyHistoryQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        UserContentStatus? status = EnumText.TryParse<UserContentStatus>(query.Status, out var parsed) ? parsed : null;
        if (query.Status is not null && status is null) return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr status to started albo completed.");
        if (!MyContentListing.Parse(query.Limit, MyContentListing.DefaultLimit, query.Cursor, MyContentListing.HistoryCursor).TryGetValue(out var list, out var invalidList)) return invalidList;
        return await listing.PageAsync(reader, userId.Value, list.After, list.Limit, MyContentListing.HistoryCursor,
            (position, take) => activity.HistoryAsync(userId.Value, status, position, take, cancellationToken), cancellationToken);
    }
}
