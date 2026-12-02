using System.Globalization;
using Materials.Application.Common;
using Materials.Application.Features.Search.SearchContents;
using Materials.Application.Paging;
using Materials.Application.Search;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Search;

/// <summary>
/// Wyszukiwanie dla czytelnika: walidacja parametrów, zapytanie do <see cref="ISearchIndex"/> (experience żądania zawsze
/// w filtrze), a potem ponowne sprawdzenie widoczności w Katalogu — trafienia, których Katalog nie pokazuje czytelnikowi
/// (nieaktualny indeks), są pomijane, kolejność silnika zostaje. Krótsza strona po pominięciu jest dopuszczalna.
/// </summary>
internal sealed class SearchContentsHandler(ISearchIndex index, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<SearchContents, Result<SearchPage>>
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;

    private const string CursorPrefix = "search|";

    public async Task<Result<SearchPage>> Handle(SearchContents query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!SearchText.Parse(query.Q).TryGetValue(out var text, out var invalidText)) return invalidText;
        if (query.Type is not null && !EnumText.TryParse<ContentType>(query.Type, out _))
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr type to article, lesson, audio albo video.");
        var limit = query.Limit ?? DefaultLimit;
        if (limit is < 1 or > MaxLimit) return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr limit musi być w zakresie 1–{MaxLimit}.");
        var offset = 0;
        if (query.Cursor is not null && !TryReadCursor(query.Cursor, out offset))
            return Failure.BadRequest(CatalogErrors.InvalidCursor, "Nieprawidłowy kursor wyszukiwania.");

        var result = await index.SearchAsync(new SearchQuery(text, reader.Language, reader.Experience,
            query.Type, query.Tag, query.Level, query.AgeBand, limit, offset, SuggestOnly: false), cancellationToken);
        var found = await summaries.ByIdsAsync([.. result.Hits.Select(h => h.ContentId)], reader, cancellationToken);
        var items = result.Hits
            .Where(h => found.ContainsKey(h.ContentId))
            .Select(h => new SearchItem(found[h.ContentId], h.Snippet))
            .ToList();
        var next = result.NextOffset is { } nextOffset ? Cursor.Encode(CursorPrefix + nextOffset, Guid.Empty) : null;
        return new SearchPage(items, next);
    }

    private static bool TryReadCursor(string cursor, out int offset)
    {
        offset = 0;
        return Cursor.TryDecode(cursor, out var key, out _)
               && key.StartsWith(CursorPrefix, StringComparison.Ordinal)
               && int.TryParse(key.AsSpan(CursorPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out offset)
               && offset is >= 0 and <= 100_000;
    }
}
