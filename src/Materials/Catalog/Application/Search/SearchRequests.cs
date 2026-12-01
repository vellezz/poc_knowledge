using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Reading;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Infrastructure.Search.Text;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Search;

/// <summary>Wyszukiwanie materiałów (<c>GET /v1/search</c>).</summary>
public sealed record SearchContents(
    ReaderContext Reader, string? Q, string? Type, string? Tag, string? Level, string? AgeBand, string? Cursor, int? Limit)
    : IRequest<Result<SearchPage>>;

/// <summary>Podpowiedzi w trakcie pisania (<c>GET /v1/search/suggest</c>).</summary>
public sealed record SuggestContents(ReaderContext Reader, string? Q) : IRequest<Result<IReadOnlyList<Suggestion>>>;

/// <summary>Przebudowa indeksu języka (<c>POST /admin/search/reindex</c>).</summary>
public sealed record ReindexSearch(string? Language) : IRequest<Result<ReindexResult>>;

/// <summary>Pozycja wyniku: streszczenie materiału (jak na listach) i fragment z <c>&lt;em&gt;</c> (albo brak).</summary>
public sealed record SearchItem(ContentSummary Content, string? Snippet);

public sealed record SearchPage(IReadOnlyList<SearchItem> Items, string? NextCursor);

public sealed record Suggestion(string Slug, string Title);

public sealed record ReindexResult(int Indexed);

public static class SearchErrors
{
    public const string InvalidQuery = "invalid_query";
}

/// <summary>
/// Wyszukiwanie dla czytelnika: walidacja parametrów, zapytanie do <see cref="ISearchIndex"/> (experience z tokenu
/// zawsze w filtrze), a potem ponowne sprawdzenie widoczności w Katalogu — trafienia, których Katalog nie pokazuje
/// czytelnikowi (nieaktualny indeks), są pomijane, kolejność silnika zostaje. Krótsza strona po pominięciu jest dopuszczalna.
/// </summary>
internal sealed class SearchRequestHandlers(
    ISearchIndex index, ISearchIndexMaintenance maintenance, ContentReadService contents, SearchSourceService source)
    : IRequestHandler<SearchContents, Result<SearchPage>>,
      IRequestHandler<SuggestContents, Result<IReadOnlyList<Suggestion>>>,
      IRequestHandler<ReindexSearch, Result<ReindexResult>>
{
    public const int MaxQueryLength = 200;
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    public const int SuggestLimit = 5;
    public const int ReindexBatchSize = 100;

    private const string CursorPrefix = "search|";

    public async Task<Result<SearchPage>> Handle(SearchContents request, CancellationToken ct)
    {
        var reader = request.Reader;
        if (await LanguageFailureAsync(reader.Language, ct) is { } language)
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
        if (await LanguageFailureAsync(reader.Language, ct) is { } language)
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

    /// <summary>
    /// Nieniszcząca przebudowa indeksu języka (naprawa utraconego indeksu, zmiana nazw tagów). Wyniki pozostają
    /// kompletne w jej trakcie, bo nic nie jest czyszczone z góry:
    /// <list type="number">
    /// <item>sprawdzenie indeksu i ustawień z pominięciem pamięci procesu (założenie, poprawa);</item>
    /// <item>wstawienie dokumentów wszystkich materiałów opublikowanych teraz w języku, partiami po <see cref="ReindexBatchSize"/>
    /// (zapamiętując, którą wersję każdego zaindeksowano) — ich liczba to wynik <c>indexed</c>;</item>
    /// <item>usunięcie dokumentów, których silnik ma więcej niż ta przebudowa wstawiła;</item>
    /// <item>dogonienie zmian z czasu przebudowy: ponowny odczyt opublikowanych wersji i uzgodnienie (jak subskrybent)
    /// każdego materiału, którego opublikowana wersja jest inna niż zaindeksowana albo którego już nie ma.</item>
    /// </list>
    /// Krok 4 naprawia także dokument usunięty w kroku 3, gdy materiał opublikowano (i zaindeksowano zdarzeniem) w trakcie.
    /// </summary>
    public async Task<Result<ReindexResult>> Handle(ReindexSearch request, CancellationToken ct)
    {
        if (await LanguageFailureAsync(request.Language, ct) is { } failure)
        {
            return failure;
        }

        var language = request.Language!;
        await maintenance.EnsureIndexAsync(language, ct);

        var indexedVersions = new Dictionary<Guid, Guid>();
        var published = await source.ListPublishedVersionsAsync(language, ct);
        await UpsertAsync(language, [.. published.Keys.Order()], indexedVersions, ct);
        var indexed = indexedVersions.Count;

        var inEngine = await maintenance.ListDocumentIdsAsync(language, ct);
        await maintenance.RemoveBatchAsync(language, [.. inEngine.Where(id => !indexedVersions.ContainsKey(id))], ct);

        var now = await source.ListPublishedVersionsAsync(language, ct);
        var changed = now.Where(p => !indexedVersions.TryGetValue(p.Key, out var version) || version != p.Value).Select(p => p.Key).ToList();
        var gone = indexedVersions.Keys.Where(id => !now.ContainsKey(id)).ToList();
        await UpsertAsync(language, changed, indexedVersions, ct);
        await maintenance.RemoveBatchAsync(language, gone, ct);

        return new ReindexResult(indexed);
    }

    /// <summary>
    /// Wstawia obecny stan wskazanych materiałów partiami; materiał, który w międzyczasie przestał być opublikowany,
    /// jest usuwany z indeksu. Zapisuje zaindeksowane wersje.
    /// </summary>
    private async Task UpsertAsync(string language, IReadOnlyList<Guid> contentIds, Dictionary<Guid, Guid> indexedVersions, CancellationToken ct)
    {
        foreach (var batch in contentIds.Chunk(ReindexBatchSize))
        {
            var contents = await source.GetPublishedAsync(batch, language, ct);
            await maintenance.IndexBatchAsync(language, [.. contents.Select(SearchDocuments.From)], ct);
            foreach (var content in contents)
            {
                indexedVersions[content.ContentId] = content.VersionId;
            }

            await maintenance.RemoveBatchAsync(language, [.. batch.Except(contents.Select(c => c.ContentId))], ct);
        }
    }

    private async Task<Failure?> LanguageFailureAsync(string? language, CancellationToken ct)
        => string.IsNullOrEmpty(language) || language.Length > 10 || !language.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
           || !await source.LanguageExistsAsync(language, ct)
            ? Failure.BadRequest(CatalogErrors.InvalidLanguage, $"Język '{language}' nie istnieje w słowniku języków.")
            : null;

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
