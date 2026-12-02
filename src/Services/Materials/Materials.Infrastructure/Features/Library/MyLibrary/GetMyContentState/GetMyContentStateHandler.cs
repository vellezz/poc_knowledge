using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;
using GetMyContentStateQuery = Materials.Application.Features.Library.MyLibrary.GetMyContentState.GetMyContentState;

namespace Materials.Infrastructure.Features.Library.MyLibrary.GetMyContentState;

internal sealed class GetMyContentStateHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, ContentSummaryReader contents)
    : IRequestHandler<GetMyContentStateQuery, Result<ContentStateDto>>
{
    public async Task<Result<ContentStateDto>> Handle(GetMyContentStateQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var visible = await contents.ByIdsAsync([query.ContentId], reader, cancellationToken);
        if (!visible.ContainsKey(query.ContentId)) return Failure.NotFound($"Materiał '{query.ContentId}' nie istnieje.");
        var states = await activity.StatesAsync(userId.Value, [query.ContentId], reader.Language, cancellationToken);
        return states[query.ContentId];
    }
}
