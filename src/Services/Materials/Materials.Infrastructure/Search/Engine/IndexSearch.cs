using Materials.Application.Features;
using Materials.Application.Features.Search;
using Materials.Domain.Common;
using Materials.Infrastructure.Search.Lemmas;
using Meilisearch;
using Microsoft.Extensions.Logging;

namespace Materials.Infrastructure.Search.Engine;

internal sealed class IndexSearch(
    MeilisearchEngine engine, IndexProvisioning provisioning, LemmatizerRegistry lemmatizers, ILogger<IndexSearch> logger)
{
    private const int CropWords = 30;

    private static readonly HashSet<string> SettingsProblems = new(StringComparer.Ordinal)
    {
        MeilisearchEngine.IndexNotFound, "invalid_search_filter", "invalid_search_sort", "invalid_search_attributes_to_search_on",
        "invalid_search_attributes_to_crop", "invalid_search_attributes_to_highlight",
    };

    private static readonly string[] Retrieved = [IndexSettings.PrimaryKey, "kind", "slug", "title", "bodyText"];
    private static readonly string[] RetrievedForSuggest = [IndexSettings.PrimaryKey, "kind", "slug", "title"];
    private static readonly string[] Formatted = ["bodyText"];

    public async Task<SearchResult> SearchAsync(SearchCriteria query, CancellationToken ct)
    {
        var uid = engine.IndexUid(query.Language);
        try
        {
            try
            {
                return await SearchOnceAsync(uid, query, ct);
            }
            catch (MeilisearchApiError e) when (e.Code is not null && SettingsProblems.Contains(e.Code))
            {
                logger.LogWarning("Indeks {Index} wymaga naprawy ({Code}); sprawdzam ustawienia i ponawiam zapytanie.", uid, e.Code);
                provisioning.Forget(uid);
                return await SearchOnceAsync(uid, query, ct);
            }
        }
        catch (MeilisearchApiError e)
        {
            logger.LogError(e, "Silnik wyszukiwania odrzucił zapytanie do {Index} kodem {Code}.", uid, e.Code);
            throw new SearchUnavailableException($"Silnik wyszukiwania odrzucił zapytanie ({e.Code}).", e);
        }
    }

    private async Task<SearchResult> SearchOnceAsync(string uid, SearchCriteria query, CancellationToken ct)
    {
        var client = engine.Client();
        await provisioning.EnsureOnceAsync(client, uid, ct);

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
            if (Guid.TryParse(hit.Id, out var id) && EnumText.TryParse<SubjectKind>(hit.Kind, out var kind) && seen.Add(id))
            {
                var snippet = query.SuggestOnly ? null : Snippet(hit, queryLemmas, lemmatizer);
                hits.Add(new SearchHit(id, kind, hit.Slug ?? string.Empty, hit.Title ?? string.Empty, snippet));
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
}
