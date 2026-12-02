using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Common;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Features.Reading;
using MediatR;
using GetMyHistoryQuery = Materials.Application.Features.Library.MyLibrary.GetMyHistory.GetMyHistory;

namespace Materials.Infrastructure.Features.Library.MyLibrary.GetMyHistory;

internal sealed class GetMyHistoryHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, MyContentListing listing)
    : IRequestHandler<GetMyHistoryQuery, Result<MyContentPage>>
{
    public async Task<Result<MyContentPage>> Handle(GetMyHistoryQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!TryParseStatus(query.Status, out var status)) return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr status to started albo completed.");
        if (!MyContentListing.Parse(query.Limit, MyContentListing.DefaultLimit, query.Cursor, MyContentListing.HistoryCursor).TryGetValue(out var list, out var invalidList)) return invalidList;
        return await listing.PageAsync(reader, userId.Value, list.After, list.Limit, MyContentListing.HistoryCursor,
            (position, take) => activity.HistoryAsync(userId.Value, status, position, take, cancellationToken), cancellationToken);
    }

    private static bool TryParseStatus(string? text, out UserContentStatus? status)
    {
        status = text switch
        {
            "started" => UserContentStatus.Started,
            "completed" => UserContentStatus.Completed,
            _ => null,
        };
        return text is null || status is not null;
    }
}
