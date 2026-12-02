using Materials.Application.Common;
using Materials.Application.Features.Search;
using Materials.Application.Features.Search.SearchContents;
using Materials.Application.Features.Search.SuggestContents;
using Materials.Application.Search;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Reading;
using Materials.Infrastructure.Search;
using Materials.Infrastructure.Search.Indexing;
using Materials.Infrastructure.Search.Text;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Infrastructure.Features.Search;

/// <summary>
/// Wyszukiwanie dla czytelnika: walidacja parametrów, zapytanie do <see cref="ISearchIndex"/> (experience z tokenu
/// zawsze w filtrze), a potem ponowne sprawdzenie widoczności w Katalogu — trafienia, których Katalog nie pokazuje
/// czytelnikowi (nieaktualny indeks), są pomijane, kolejność silnika zostaje. Krótsza strona po pominięciu jest dopuszczalna.
/// </summary>
internal sealed class SearchQueryHandlers(ISearchIndex index, ContentReadService contents, SearchSourceService source)
    : IRequestHandler<SearchContents, Result<SearchPage>>,
      IRequestHandler<SuggestContents, Result<IReadOnlyList<Suggestion>>>
{
    public const int MaxQueryLength = 200;
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    public const int SuggestLimit = 5;

    private const string CursorPrefix = "search|";

    public async Task<Result<SearchPage>> Handle(SearchContents request, CancellationToken ct)
    {
        var reader = request.Reader;
        if (await SearchLanguages.FailureAsync(source, reader.Language, ct) is { } language)
        {
            return language;
        }

        if (QueryFailure(request.Q, out var text) is { } query)
        {
            return query;
        }

        if (request.Type is not null && !EnumText.TryParse<ContentType>(request.Type, out _))
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr type to article, lesson, audio albo video.");
        }

        var limit = request.Limit ?? DefaultLimit;
        if (limit is < 1 or > MaxLimit)
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr limit musi być w zakresie 1–{MaxLimit}.");
        }

        var offset = 0;
        if (request.Cursor is not null && !TryReadCursor(request.Cursor, out offset))
        {
            return Failure.BadRequest(CatalogErrors.InvalidCursor, "Nieprawidłowy kursor wyszukiwania.");
        }

        var result = await index.SearchAsync(new SearchQuery(text, reader.Language, reader.Experience,
            request.Type, request.Tag, request.Level, request.AgeBand, limit, offset, SuggestOnly: false), ct);

        var summaries = await contents.GetSummariesByIdsAsync([.. result.Hits.Select(h => h.ContentId)], reader.Experience, reader.Language, ct);
        var items = result.Hits
            .Where(h => summaries.ContainsKey(h.ContentId))
            .Select(h => new SearchItem(summaries[h.ContentId], h.Snippet))
            .ToList();
        var next = result.NextOffset is { } nextOffset ? Cursor.Encode(CursorPrefix + nextOffset, Guid.Empty) : null;
        return new SearchPage(items, next);
    }

    public async Task<Result<IReadOnlyList<Suggestion>>> Handle(SuggestContents request, CancellationToken ct)
    {
        var reader = request.Reader;
        if (await SearchLanguages.FailureAsync(source, reader.Language, ct) is { } language)
        {
            return language;
        }

        if (QueryFailure(request.Q, out var text) is { } query)
        {
            return query;
        }

        var result = await index.SearchAsync(new SearchQuery(text, reader.Language, reader.Experience,
            null, null, null, null, SuggestLimit, 0, SuggestOnly: true), ct);
        var summaries = await contents.GetSummariesByIdsAsync([.. result.Hits.Select(h => h.ContentId)], reader.Experience, reader.Language, ct);
        return result.Hits
            .Where(h => summaries.ContainsKey(h.ContentId))
            .Select(h => new Suggestion(summaries[h.ContentId].Slug, summaries[h.ContentId].Title))
            .ToList();
    }

    /// <summary><c>q</c> po obcięciu odstępów: niepusty, najwyżej 200 znaków, z co najmniej jednym słowem.</summary>
    private static Failure? QueryFailure(string? q, out string text)
    {
        text = q?.Trim() ?? string.Empty;
        if (text.Length == 0 || text.Length > MaxQueryLength || Words.Split(text).Count == 0)
        {
            return Failure.BadRequest(SearchErrors.InvalidQuery,
                $"Parametr q musi zawierać co najmniej jedno słowo i mieć najwyżej {MaxQueryLength} znaków.");
        }

        return null;
    }

    private static bool TryReadCursor(string cursor, out int offset)
    {
        offset = 0;
        return Cursor.TryDecode(cursor, out var key, out _)
               && key.StartsWith(CursorPrefix, StringComparison.Ordinal)
               && int.TryParse(key.AsSpan(CursorPrefix.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out offset)
               && offset is >= 0 and <= 100_000;
    }
}
