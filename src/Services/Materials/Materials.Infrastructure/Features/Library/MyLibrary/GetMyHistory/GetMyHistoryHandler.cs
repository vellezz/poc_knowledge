using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Common;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyHistory;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library.MyLibrary.GetMyHistory;

internal sealed class GetMyHistoryHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, MyContentListing listing)
    : IRequestHandler<GetMyHistoryQuery, Result<Page<MyContentItem>>>
{
    public async Task<Result<Page<MyContentItem>>> Handle(GetMyHistoryQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!QueryParameter.OptionalEnum<UserContentStatus>(query.Status, "status").TryGetValue(out var status, out var invalidStatus)) return invalidStatus;
        if (!PageRequest<ActivityKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var rows = await activity.HistoryAsync(userId, reader, status, page.After, page.Limit + 1, cancellationToken);
        return await listing.PageAsync(reader, userId, page, rows, cancellationToken);
    }
}
