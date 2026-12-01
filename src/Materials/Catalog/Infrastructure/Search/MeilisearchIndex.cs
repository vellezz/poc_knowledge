using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Materials.Catalog.Application.Search;
using Materials.Catalog.Infrastructure.Search.Engine;
using Materials.Catalog.Infrastructure.Search.Lemmas;
using Meilisearch;
using Meilisearch.QueryParameters;
using Microsoft.Extensions.Options;
using SearchQuery = Materials.Catalog.Application.Search.SearchQuery;

namespace Materials.Catalog.Infrastructure.Search;

/// <summary>
/// <see cref="ISearchIndex"/> na Meilisearch: indeks na język (<c>{IndexPrefix}{język}</c>, klucz <c>contentId</c>).
/// </summary>
/// <remarks>
/// <para>Ustawienia indeksu: brakujący indeks jest zakładany, ustawienia różne od oczekiwanych są poprawiane (także po
/// zmianie ustawień w nowym wdrożeniu). Zapisy i operacje utrzymaniowe sprawdzają to za każdym razem, więc indeks
/// utracony w silniku nigdy nie powstaje od nowa z domyślnymi ustawieniami przez sam zapis dokumentów. Wyszukiwanie
/// pamięta wynik sprawdzenia w procesie; gdy silnik odpowie, że indeksu nie ma albo filtr jest nieprawidłowy (np. indeks
/// założony przez silnik z domyślnymi ustawieniami), wpis jest zapominany, indeks sprawdzany i naprawiany, a zapytanie
/// ponawiane raz. Każdy inny błąd silnika na ścieżce zapytania to <see cref="SearchUnavailableException"/>.</para>
/// <para>Zmiany w indeksie czekają na zakończenie zadania silnika (najwyżej <see cref="MeilisearchOptions.TaskTimeout"/>)
/// i rzucają <see cref="SearchIndexingException"/>, gdy zadanie lub żądanie się nie powiodło — outbox ponawia zdarzenie.</para>
/// <para>Wyszukiwanie to jedno wywołanie multi-search z federacją (<see cref="QueryVariants"/>): wyniki scalone przez
/// silnik według trafności, bez powtórzeń materiału.</para>
/// </remarks>
public sealed partial class MeilisearchIndex(
    IHttpClientFactory httpClients, IOptions<MeilisearchOptions> options, LemmatizerRegistry lemmatizers,
    ILogger<MeilisearchIndex> logger)
    : ISearchIndex, ISearchIndexMaintenance
{
    public const string HttpClientName = "meilisearch";

    private const string IndexNotFound = "index_not_found";
    private const string IndexAlreadyExists = "index_already_exists";
    private const int CropWords = 30;
    private const int DocumentPage = 1000;

    /// <summary>Kody błędów silnika oznaczające brak indeksu albo ustawienia niezgodne z zapytaniem.</summary>
    private static readonly HashSet<string> SettingsProblems = new(StringComparer.Ordinal)
    {
        IndexNotFound, "invalid_search_filter", "invalid_search_sort", "invalid_search_attributes_to_search_on",
        "invalid_search_attributes_to_crop", "invalid_search_attributes_to_highlight",
    };

    private static readonly string[] Retrieved = ["contentId", "slug", "title", "bodyText"];
    private static readonly string[] RetrievedForSuggest = ["contentId", "slug", "title"];
    private static readonly string[] Formatted = ["bodyText"];

    private readonly ConcurrentDictionary<string, bool> _ensured = new(StringComparer.Ordinal);

    [GeneratedRegex("^[a-z0-9-]{1,64}$")]
    private static partial Regex LanguageCode();

    public async Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken ct)
    {
        var uid = IndexUid(query.Language);
        try
        {
            try
            {
                return await SearchOnceAsync(uid, query, ct);
            }
            catch (MeilisearchApiError e) when (e.Code is not null && SettingsProblems.Contains(e.Code))
            {
                logger.LogWarning("Indeks {Index} wymaga naprawy ({Code}); sprawdzam ustawienia i ponawiam zapytanie.", uid, e.Code);
                _ensured.TryRemove(uid, out _);
                return await SearchOnceAsync(uid, query, ct);
            }
        }
        catch (MeilisearchApiError e)
        {
            logger.LogError(e, "Silnik wyszukiwania odrzucił zapytanie do {Index} kodem {Code}.", uid, e.Code);
            throw new SearchUnavailableException($"Silnik wyszukiwania odrzucił zapytanie ({e.Code}).", e);
        }
    }

    public async Task IndexAsync(SearchDocument document, CancellationToken ct)
        => await IndexBatchAsync(document.Language, [document], ct);

    public async Task IndexBatchAsync(string language, IReadOnlyList<SearchDocument> documents, CancellationToken ct)
    {
        var uid = IndexUid(language);
        if (documents.Any(d => d.Language != language))
        {
            throw new ArgumentException("Wszystkie dokumenty partii muszą być w języku indeksu.", nameof(documents));
        }

        if (documents.Count == 0)
        {
            return;
        }

        await WriteAsync(uid, async client =>
        {
            // Zawsze pełne sprawdzenie: zapis do utraconego indeksu założyłby go z domyślnymi ustawieniami.
            await EnsureIndexAsync(client, uid, ct);
            var lemmatizer = lemmatizers.For(language);
            var task = await client.Index(uid).AddDocumentsAsync(
                documents.Select(d => IndexedDocument.From(d, lemmatizer)), IndexSettings.PrimaryKey, ct);
            await WaitAsync(client, task, ct);
        });
    }

    public async Task RemoveAsync(Guid contentId, string language, CancellationToken ct)
        => await RemoveBatchAsync(language, [contentId], ct);

    public async Task RemoveBatchAsync(string language, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
    {
        var uid = IndexUid(language);
        if (contentIds.Count == 0)
        {
            return;
        }

        await WriteAsync(uid, async client =>
        {
            TaskInfo task;
            try
            {
                task = await client.Index(uid).DeleteDocumentsAsync(contentIds.Select(id => id.ToString()), ct);
            }
            catch (MeilisearchApiError e) when (e.Code == IndexNotFound)
            {
                return; // brak indeksu = brak dokumentów; usuwanie indeksu nie zakłada
            }

            await WaitAsync(client, task, ct, tolerated: IndexNotFound);
        });
    }

    public async Task EnsureIndexAsync(string language, CancellationToken ct)
    {
        var uid = IndexUid(language);
        await WriteAsync(uid, client => EnsureIndexAsync(client, uid, ct));
    }

    public async Task<IReadOnlyList<Guid>> ListDocumentIdsAsync(string language, CancellationToken ct)
    {
        var uid = IndexUid(language);
        var ids = new List<Guid>();
        await WriteAsync(uid, async client =>
        {
            for (var offset = 0; ; offset += DocumentPage)
            {
                var page = await client.Index(uid).GetDocumentsAsync<DocumentId>(
                    new DocumentsQuery { Limit = DocumentPage, Offset = offset, Fields = [IndexSettings.PrimaryKey] }, ct);
                var results = page.Results?.ToList() ?? [];
                ids.AddRange(results.Select(d => Guid.TryParse(d.ContentId, out var id) ? id : (Guid?)null).OfType<Guid>());
                if (results.Count < DocumentPage)
                {
                    break;
                }
            }
        });
        return ids;
    }

    private async Task<SearchResult> SearchOnceAsync(string uid, SearchQuery query, CancellationToken ct)
    {
        var client = Client();
        if (!_ensured.ContainsKey(uid))
        {
            await EnsureIndexAsync(client, uid, ct);
        }

        var lemmatizer = lemmatizers.For(query.Language);
        var filter = SearchFilter.For(query);
        var federated = new FederatedMultiSearchQuery
        {
            Queries = [.. QueryVariants.For(query.Text, lemmatizer).Select(text => Query(uid, text, filter, query.SuggestOnly))],
            FederationOptions = new MultiSearchFederationOptions { Offset = query.Offset, Limit = query.Limit + 1 },
        };
        var response = await client.FederatedMultiSearchAsync<IndexedHit>(federated, ct);

        var queryLemmas = QueryVariants.Lemmas(query.Text, lemmatizer);
        var hits = new List<SearchHit>();
        var seen = new HashSet<Guid>();
        foreach (var hit in response.Hits ?? [])
        {
            if (Guid.TryParse(hit.ContentId, out var id) && seen.Add(id))
            {
                var snippet = query.SuggestOnly ? null : Snippet(hit, queryLemmas, lemmatizer);
                hits.Add(new SearchHit(id, hit.Slug ?? string.Empty, hit.Title ?? string.Empty, snippet));
            }
        }

        var more = hits.Count > query.Limit;
        return new SearchResult([.. hits.Take(query.Limit)], more ? query.Offset + query.Limit : null);
    }

    private static FederatedSearchQuery Query(string uid, string text, string filter, bool suggest) => new()
    {
        IndexUid = uid,
        Q = text,
        Filter = filter,
        AttributesToRetrieve = suggest ? RetrievedForSuggest : Retrieved,
        AttributesToSearchOn = suggest ? IndexSettings.TitleAttributes : null,
        AttributesToCrop = suggest ? null : Formatted,
        CropLength = suggest ? null : CropWords,
        CropMarker = suggest ? null : "…",
        AttributesToHighlight = suggest ? null : Formatted,
        HighlightPreTag = suggest ? null : Highlight.PreTag,
        HighlightPostTag = suggest ? null : Highlight.PostTag,
    };

    /// <summary>Przycięcie silnika, jeśli podświetla trafienie; inaczej fragment z lematów; inaczej brak.</summary>
    private static string? Snippet(IndexedHit hit, IReadOnlyCollection<string> queryLemmas, ILemmatizer? lemmatizer)
    {
        if (hit.Formatted?.BodyText is { } formatted && Highlight.HasMatch(formatted))
        {
            return Highlight.ToHtml(formatted);
        }

        return string.IsNullOrEmpty(hit.BodyText)
            ? null
            : SnippetBuilder.Build(hit.BodyText, queryLemmas, lemmatizer ?? NoLemmatizer.Instance);
    }

    /// <summary>
    /// Pełne sprawdzenie indeksu (bez pamięci): załóż brakujący, popraw różne od oczekiwanych ustawienia. Po sukcesie
    /// wynik jest zapamiętany dla wyszukiwania.
    /// </summary>
    private async Task EnsureIndexAsync(MeilisearchClient client, string uid, CancellationToken ct)
    {
        Settings? current = null;
        try
        {
            current = await client.Index(uid).GetSettingsAsync(ct);
        }
        catch (MeilisearchApiError e) when (e.Code == IndexNotFound)
        {
            var created = await client.CreateIndexAsync(uid, IndexSettings.PrimaryKey, ct);
            await WaitAsync(client, created, ct, tolerated: IndexAlreadyExists);
        }

        if (current is null || !IndexSettings.Match(current))
        {
            var updated = await client.Index(uid).UpdateSettingsAsync(IndexSettings.Desired(), ct);
            await WaitAsync(client, updated, ct);
        }

        _ensured[uid] = true;
    }

    /// <summary>Operacja zapisu: błąd API silnika (4xx) staje się <see cref="SearchIndexingException"/>.</summary>
    private async Task WriteAsync(string uid, Func<MeilisearchClient, Task> write)
    {
        try
        {
            await write(Client());
        }
        catch (MeilisearchApiError e)
        {
            _ensured.TryRemove(uid, out _);
            throw new SearchIndexingException($"Silnik odrzucił zmianę indeksu {uid} ({e.Code}).", e);
        }
    }

    private async Task WaitAsync(MeilisearchClient client, TaskInfo task, CancellationToken ct, string? tolerated = null)
    {
        var timeout = options.Value.TaskTimeout;
        TaskResource done;
        try
        {
            done = await client.WaitForTaskAsync(task.TaskUid, timeout.TotalMilliseconds, intervalMs: 20, ct);
        }
        catch (MeilisearchTimeoutError e)
        {
            throw new SearchIndexingException($"Zadanie silnika {task.TaskUid} ({task.Type}) nie zakończyło się w ciągu {timeout}.", e);
        }

        if (done.Status == TaskInfoStatus.Succeeded)
        {
            return;
        }

        var code = done.Error?.GetValueOrDefault("code");
        if (tolerated is not null && code == tolerated)
        {
            return;
        }

        throw new SearchIndexingException(
            $"Zadanie silnika {task.TaskUid} ({task.Type}) zakończyło się stanem {done.Status}: {code} {done.Error?.GetValueOrDefault("message")}");
    }

    private MeilisearchClient Client() => new(httpClients.CreateClient(HttpClientName), options.Value.ApiKey);

    private string IndexUid(string language)
        => LanguageCode().IsMatch(language)
            ? options.Value.IndexPrefix + language
            : throw new ArgumentException($"Nieprawidłowy kod języka '{language}'.", nameof(language));

    private sealed class DocumentId
    {
        [JsonPropertyName("contentId")] public string? ContentId { get; set; }
    }
}
