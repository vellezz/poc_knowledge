using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyContinue;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library.MyLibrary.GetMyContinue;

internal sealed class GetMyContinueHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, MyContentListing listing)
    : IRequestHandler<GetMyContinueQuery, Result<ItemList<MyContentItem>>>
{
    public async Task<Result<ItemList<MyContentItem>>> Handle(GetMyContinueQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!PageRequest<ActivityKey>.Create(query.Limit, null, PageLimit.ContinueDefault).TryGetValue(out var first, out var invalidPage)) return invalidPage;
        var rows = await activity.HistoryAsync(userId, reader, UserContentStatus.Started, null, first.Limit, cancellationToken);
        var page = await listing.PageAsync(reader, userId, first, rows, cancellationToken);
        return new ItemList<MyContentItem>(page.Items);
    }
}
