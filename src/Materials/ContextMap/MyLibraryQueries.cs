using System.Globalization;
using Materials.Activity.Application.Reading;
using Materials.Activity.Domain.Model;
using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Reading;
using Materials.Catalog.Infrastructure.Queries.Reading;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.ContextMap;

/// <summary>Pozycja list „moje”: streszczenie materiału (widocznego dla żądania) i stan użytkownika.</summary>
public sealed record MyContentItem(ContentSummary Content, ContentStateDto State);

public sealed record MyContentPage(IReadOnlyList<MyContentItem> Items, string? NextCursor);

public sealed record MyContentList(IReadOnlyList<MyContentItem> Items);

/// <summary>Ulubione (<c>GET /v1/me/favorites</c>), od najnowszego dodania.</summary>
public sealed record GetMyFavorites(ReaderContext Reader, string UserId, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;

/// <summary>Historia (<c>GET /v1/me/history?status=started|completed</c>), od najnowszej aktywności.</summary>
public sealed record GetMyHistory(ReaderContext Reader, string UserId, string? Status, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;

/// <summary>„Kontynuuj” (<c>GET /v1/me/continue</c>): rozpoczęte, nieukończone, od najnowszej aktywności; bez kursora.</summary>
public sealed record GetMyContinue(ReaderContext Reader, string UserId, int? Limit) : IRequest<Result<MyContentList>>;

/// <summary>Stan materiału (<c>GET /v1/me/contents/{contentId}/state</c>).</summary>
public sealed record GetMyContentState(ReaderContext Reader, string UserId, Guid ContentId) : IRequest<Result<ContentStateDto>>;

/// <summary>
/// Odczyty przekrojowe „moje” składane z dwóch odczytów bez złączeń między schematami: strona identyfikatorów
/// z Aktywności (keyset po czasie malejąco i materiale) → <see cref="ContentReadService.GetSummariesByIdsAsync"/>
/// (widoczność dla experience i języka żądania) → stany pozycji jednym odczytem na tabelę.
/// </summary>
/// <remarks>
/// Materiał niewidoczny teraz (wycofany, inne experience, brak wersji w języku, usunięty) jest pomijany, wiersze
/// Aktywności zostają. Żeby strona w środku listy nie była pusta ani krótka, kolejne strony Aktywności są czytane, aż
/// zbierze się <c>limit</c> widocznych pozycji albo skończą się dane — najwyżej <see cref="MaxUnderlyingPages"/> stron
/// na żądanie. Kursor wskazuje ostatni zużyty wiersz Aktywności (także niewidoczny, pominięty po ostatniej pozycji),
/// więc następna strona niczego nie pomija ani nie powtarza.
/// </remarks>
internal sealed class MyLibraryQueries(ActivityReadService activity, ContentReadService contents)
    : IRequestHandler<GetMyFavorites, Result<MyContentPage>>,
      IRequestHandler<GetMyHistory, Result<MyContentPage>>,
      IRequestHandler<GetMyContinue, Result<MyContentList>>,
      IRequestHandler<GetMyContentState, Result<ContentStateDto>>
{
    public const int DefaultLimit = 20;
    public const int DefaultContinueLimit = 10;
    public const int MaxLimit = 50;
    public const int MaxUnderlyingPages = 10;

    private const string FavoritesCursor = "fav|";
    private const string HistoryCursor = "hist|";

    public async Task<Result<MyContentPage>> Handle(GetMyFavorites request, CancellationToken ct)
    {
        var parsed = await ParseAsync(request.Reader, request.Limit, DefaultLimit, request.Cursor, FavoritesCursor, ct);
        if (!parsed.IsSuccess)
            return parsed.Failure!;

        var (limit, after) = parsed.Value;
        return await PageAsync(request.Reader, request.UserId, after, limit, FavoritesCursor,
            (position, take) => activity.FavoritesAsync(request.UserId, position, take, ct), ct);
    }

    public async Task<Result<MyContentPage>> Handle(GetMyHistory request, CancellationToken ct)
    {
        if (!TryParseStatus(request.Status, out var status))
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr status to started albo completed.");
        var parsed = await ParseAsync(request.Reader, request.Limit, DefaultLimit, request.Cursor, HistoryCursor, ct);
        if (!parsed.IsSuccess)
            return parsed.Failure!;

        var (limit, after) = parsed.Value;
        return await PageAsync(request.Reader, request.UserId, after, limit, HistoryCursor,
            (position, take) => activity.HistoryAsync(request.UserId, status, position, take, ct), ct);
    }

    public async Task<Result<MyContentList>> Handle(GetMyContinue request, CancellationToken ct)
    {
        var parsed = await ParseAsync(request.Reader, request.Limit, DefaultContinueLimit, null, HistoryCursor, ct);
        if (!parsed.IsSuccess)
            return parsed.Failure!;

        var page = await PageAsync(request.Reader, request.UserId, null, parsed.Value.Limit, HistoryCursor,
            (position, take) => activity.HistoryAsync(request.UserId, UserContentStatus.Started, position, take, ct), ct);
        return new MyContentList(page.Items);
    }

    public async Task<Result<ContentStateDto>> Handle(GetMyContentState request, CancellationToken ct)
    {
        var reader = request.Reader;
        if (!await contents.LanguageExistsAsync(reader.Language, ct))
            return LanguageFailure(reader.Language);

        var summaries = await contents.GetSummariesByIdsAsync([request.ContentId], reader.Experience, reader.Language, ct);
        if (!summaries.ContainsKey(request.ContentId))
            return Failure.NotFound($"Materiał '{request.ContentId}' nie istnieje.");

        var states = await activity.StatesAsync(request.UserId, [request.ContentId], reader.Language, ct);
        return states[request.ContentId];
    }

    /// <summary>Widoczne pozycje od <paramref name="after"/>: kolejne strony Aktywności, aż zbierze się <paramref name="limit"/>.</summary>
    private async Task<MyContentPage> PageAsync(
        ReaderContext reader, string userId, ActivityKey? after, int limit, string cursorPrefix,
        Func<ActivityKey?, int, Task<IReadOnlyList<ActivityEntry>>> read, CancellationToken ct)
    {
        var fetch = limit + 1;
        var visible = new List<ContentSummary>();
        var position = after;
        var more = true;
        for (var page = 0; page < MaxUnderlyingPages && more; page++)
        {
            var rows = await read(position, fetch);
            var summaries = await contents.GetSummariesByIdsAsync([.. rows.Select(r => r.ContentId)], reader.Experience, reader.Language, ct);
            var full = false;
            foreach (var row in rows)
            {
                var shown = summaries.TryGetValue(row.ContentId, out var summary);
                if (shown && visible.Count == limit)
                {
                    full = true; // jest kolejna widoczna pozycja: strona pełna, ten wiersz zostaje dla następnej
                    break;
                }

                position = row.Key; // zużyty — także niewidoczny wiersz za ostatnią pozycją strony
                if (shown)
                    visible.Add(summary!);
            }

            more = full || rows.Count == fetch;
            if (full)
                break;
        }

        var states = await activity.StatesAsync(userId, [.. visible.Select(s => s.Id)], reader.Language, ct);
        var items = visible.Select(s => new MyContentItem(s, states[s.Id])).ToList();
        var next = more && position is { } last ? EncodeCursor(cursorPrefix, last) : null;
        return new MyContentPage(items, next);
    }

    /// <summary>Wspólna walidacja: <c>limit</c> 1–50, kursor tej listy, język ze słownika.</summary>
    private async Task<Result<ListRequest>> ParseAsync(
        ReaderContext reader, int? requestedLimit, int defaultLimit, string? cursor, string cursorPrefix, CancellationToken ct)
    {
        var limit = requestedLimit ?? defaultLimit;
        if (limit is < 1 or > MaxLimit)
            return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr limit musi być od 1 do {MaxLimit}.");

        ActivityKey? after = null;
        if (cursor is not null && !TryDecodeCursor(cursor, cursorPrefix, out after))
            return Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny albo pochodzi z innej listy.");

        if (!await contents.LanguageExistsAsync(reader.Language, ct))
            return LanguageFailure(reader.Language);

        return new ListRequest(limit, after);
    }

    private sealed record ListRequest(int Limit, ActivityKey? After);

    private static Failure LanguageFailure(string language)
        => Failure.BadRequest(CatalogErrors.InvalidLanguage, $"Język '{language}' nie istnieje w słowniku języków.");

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

    private static string EncodeCursor(string prefix, ActivityKey key)
        => Cursor.Encode(prefix + key.At.ToString("O", CultureInfo.InvariantCulture), key.ContentId);

    private static bool TryDecodeCursor(string cursor, string prefix, out ActivityKey? key)
    {
        key = null;
        if (!Cursor.TryDecode(cursor, out var text, out var id) || !text.StartsWith(prefix, StringComparison.Ordinal)
            || !DateTimeOffset.TryParseExact(text[prefix.Length..], "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
            return false;

        key = new ActivityKey(at, id);
        return true;
    }
}
