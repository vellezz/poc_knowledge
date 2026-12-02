using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Common;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyHistory;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library;

/// <summary>
/// Historia użytkownika żądania od najnowszej aktywności (opcjonalnie tylko rozpoczęte albo ukończone), tylko materiały
/// widoczne teraz (<see cref="MyContentListing"/>).
/// </summary>
internal sealed class GetMyHistoryHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, MyContentListing listing)
    : IRequestHandler<GetMyHistory, Result<MyContentPage>>
{
    public async Task<Result<MyContentPage>> Handle(GetMyHistory query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!TryParseStatus(query.Status, out var status)) return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr status to started albo completed.");
        if (!MyContentListing.Parse(query.Limit, MyContentListing.DefaultLimit, query.Cursor, MyContentListing.HistoryCursor).TryGetValue(out var list, out var invalidList)) return invalidList;
        return await listing.PageAsync(reader, userId.Value, list.After, list.Limit, MyContentListing.HistoryCursor,
            (position, take) => activity.HistoryAsync(userId.Value, status, position, take, cancellationToken), cancellationToken);
    }

    /// <summary>Filtr historii: brak (oba stany), <c>started</c> albo <c>completed</c>; inna wartość jest błędem.</summary>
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
