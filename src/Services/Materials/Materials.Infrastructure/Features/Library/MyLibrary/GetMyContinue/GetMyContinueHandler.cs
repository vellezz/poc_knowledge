using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.MyLibrary.GetMyContinue;
using Materials.Application.Features.Library;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Features.Reading;
using MediatR;
using GetMyContinueQuery = Materials.Application.Features.Library.MyLibrary.GetMyContinue.GetMyContinue;

namespace Materials.Infrastructure.Features.Library.MyLibrary.GetMyContinue;

internal sealed class GetMyContinueHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, MyContentListing listing)
    : IRequestHandler<GetMyContinueQuery, Result<MyContentList>>
{
    public async Task<Result<MyContentList>> Handle(GetMyContinueQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!MyContentListing.Parse(query.Limit, MyContentListing.DefaultContinueLimit, null, MyContentListing.HistoryCursor).TryGetValue(out var list, out var invalidList)) return invalidList;
        var page = await listing.PageAsync(reader, userId.Value, null, list.Limit, MyContentListing.HistoryCursor,
            (position, take) => activity.HistoryAsync(userId.Value, UserContentStatus.Started, position, take, cancellationToken), cancellationToken);
        return new MyContentList(page.Items);
    }
}
