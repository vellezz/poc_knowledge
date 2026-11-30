using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Materials.Search.Engine;
using Materials.Search.Lemmas;
using Meilisearch;
using Microsoft.Extensions.Options;

namespace Materials.Search;

/// <summary>
/// <see cref="ISearchIndex"/> na Meilisearch: indeks na język (<c>{IndexPrefix}{język}</c>, klucz <c>contentId</c>).
/// </summary>
/// <remarks>
/// <para>Ustawienia indeksu są sprawdzane leniwie przy pierwszym użyciu języka w procesie: brakujący indeks jest
/// zakładany, ustawienia różne od oczekiwanych są poprawiane (także po zmianie ustawień w nowym wdrożeniu). Wynik jest
/// pamiętany w procesie po pierwszym udanym sprawdzeniu.</para>
/// <para>Zmiany w indeksie czekają na zakończenie zadania silnika (najwyżej <see cref="MeilisearchOptions.TaskTimeout"/>)
/// i rzucają wyjątek, gdy zadanie się nie powiodło lub nie skończyło — dzięki temu outbox ponawia zdarzenie.</para>
/// <para>Wyszukiwanie to jedno wywołanie multi-search z federacją (<see cref="QueryVariants"/>): wyniki scalone przez
/// silnik według trafności, bez powtórzeń materiału.</para>
/// </remarks>
public sealed partial class MeilisearchIndex(
    IHttpClientFactory httpClients, IOptions<MeilisearchOptions> options, LemmatizerRegistry lemmatizers)
    : ISearchIndex, ISearchIndexMaintenance
{
    public const string HttpClientName = "meilisearch";

    private const string IndexNotFound = "index_not_found";
    private const string IndexAlreadyExists = "index_already_exists";
    private const int CropWords = 30;

    private static readonly string[] Retrieved = ["contentId", "slug", "title", "bodyText"];
    private static readonly string[] RetrievedForSuggest = ["contentId", "slug", "title"];
    private static readonly string[] Formatted = ["bodyText"];

    private readonly ConcurrentDictionary<string, bool> _ensured = new(StringComparer.Ordinal);

    [GeneratedRegex("^[a-z0-9-]{1,64}$")]
    private static partial Regex LanguageCode();

    public async Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken ct)
    {
        var uid = IndexUid(query.Language);
        var client = Client();
        await EnsureIndexAsync(client, uid, ct);

        var lemmatizer = lemmatizers.For(query.Language);
        var filter = SearchFilter.For(query);
        var federated = new FederatedMultiSearchQuery
        {
            Queries = [.. QueryVariants.For(query.Text, lemmatizer).Select(text => Query(uid, text, filter, query.SuggestOnly))],
            FederationOptions = new MultiSearchFederationOptions { Offset = query.Offset, Limit = query.Limit + 1 },
        };

        ISearchable<IndexedHit> response;
        try
        {
            response = await client.FederatedMultiSearchAsync<IndexedHit>(federated, ct);
        }
        catch (MeilisearchApiError e) when (e.Code == IndexNotFound)
        {
            // Indeks usunięty poza serwisem: następne użycie założy go od nowa.
            _ensured.TryRemove(uid, out _);
            return new SearchResult([], null);
        }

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

        var client = Client();
        await EnsureIndexAsync(client, uid, ct);
        var lemmatizer = lemmatizers.For(language);
        var task = await client.Index(uid).AddDocumentsAsync(
            documents.Select(d => IndexedDocument.From(d, lemmatizer)), IndexSettings.PrimaryKey, ct);
        await WaitAsync(client, task, ct);
    }

    public async Task RemoveAsync(Guid contentId, string language, CancellationToken ct)
    {
        var uid = IndexUid(language);
        var client = Client();
        TaskInfo task;
        try
        {
            task = await client.Index(uid).DeleteOneDocumentAsync(contentId.ToString(), ct);
        }
        catch (MeilisearchApiError e) when (e.Code == IndexNotFound)
        {
            return; // brak indeksu = brak dokumentu
        }

        await WaitAsync(client, task, ct, tolerated: IndexNotFound);
    }

    public async Task ClearAsync(string language, CancellationToken ct)
    {
        var uid = IndexUid(language);
        var client = Client();
        await EnsureIndexAsync(client, uid, ct);
        var task = await client.Index(uid).DeleteAllDocumentsAsync(ct);
        await WaitAsync(client, task, ct);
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

    private async Task EnsureIndexAsync(MeilisearchClient client, string uid, CancellationToken ct)
    {
        if (_ensured.ContainsKey(uid))
        {
            return;
        }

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
}
