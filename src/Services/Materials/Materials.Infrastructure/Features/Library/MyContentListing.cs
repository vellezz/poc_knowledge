using System.Globalization;
using Materials.Application.Common;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Reading;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;

namespace Materials.Infrastructure.Features.Library;

/// <summary>
/// Listy „moje” (ulubione, historia, „kontynuuj”) składane z dwóch odczytów: strona identyfikatorów z biblioteki
/// użytkownika (keyset po czasie malejąco i materiale) → <see cref="ContentSummaryReader.ByIdsAsync"/> (widoczność dla
/// experience i języka żądania) → stany pozycji jednym odczytem na tabelę. Wspólne dla handlerów tych list.
/// </summary>
/// <remarks>
/// Materiał niewidoczny teraz (wycofany, inne experience, brak wersji w języku, usunięty) jest pomijany, wiersze
/// biblioteki zostają. Żeby strona w środku listy nie była pusta ani krótka, kolejne strony biblioteki są czytane, aż
/// zbierze się <c>limit</c> widocznych pozycji albo skończą się dane — najwyżej <see cref="MaxUnderlyingPages"/> stron
/// na żądanie. Kursor wskazuje ostatni zużyty wiersz biblioteki (także niewidoczny, pominięty po ostatniej pozycji),
/// więc następna strona niczego nie pomija ani nie powtarza.
/// </remarks>
internal sealed class MyContentListing(ActivityReader activity, ContentSummaryReader contents)
{
    public const int DefaultLimit = 20;
    public const int DefaultContinueLimit = 10;
    public const int MaxLimit = 50;
    public const int MaxUnderlyingPages = 10;
    public const string FavoritesCursor = "fav|";
    public const string HistoryCursor = "hist|";

    /// <summary>Parametry listy: <c>limit</c> 1–50 i kursor tej listy (<paramref name="cursorPrefix"/>).</summary>
    public static Result<(int Limit, ActivityKey? After)> Parse(int? requestedLimit, int defaultLimit, string? cursor, string cursorPrefix)
    {
        var limit = requestedLimit ?? defaultLimit;
        if (limit is < 1 or > MaxLimit) return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr limit musi być od 1 do {MaxLimit}.");
        ActivityKey? after = null;
        if (cursor is not null && !TryDecodeCursor(cursor, cursorPrefix, out after))
            return Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny albo pochodzi z innej listy.");
        return (limit, after);
    }

    /// <summary>Widoczne pozycje od <paramref name="after"/>: kolejne strony biblioteki, aż zbierze się <paramref name="limit"/>.</summary>
    public async Task<MyContentPage> PageAsync(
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
            var summaries = await contents.ByIdsAsync([.. rows.Select(r => r.ContentId)], reader, ct);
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
