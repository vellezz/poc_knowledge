using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyContentState;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library;

/// <summary>Stan materiału użytkownika żądania dla języka żądania; materiał niewidoczny teraz to 404.</summary>
internal sealed class GetMyContentStateHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, ContentSummaryReader contents)
    : IRequestHandler<GetMyContentState, Result<ContentStateDto>>
{
    public async Task<Result<ContentStateDto>> Handle(GetMyContentState query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var visible = await contents.ByIdsAsync([query.ContentId], reader, cancellationToken);
        if (!visible.ContainsKey(query.ContentId)) return Failure.NotFound($"Materiał '{query.ContentId}' nie istnieje.");
        var states = await activity.StatesAsync(userId.Value, [query.ContentId], reader.Language, cancellationToken);
        return states[query.ContentId];
    }
}
