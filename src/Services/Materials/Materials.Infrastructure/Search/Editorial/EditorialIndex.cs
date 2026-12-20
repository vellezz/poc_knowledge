using System.Text.Json.Serialization;
using Materials.Application.Features;
using Materials.Domain.Common;
using Materials.Infrastructure.Search.Engine;
using Meilisearch;
using Meilisearch.QueryParameters;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Search.Editorial;

// The index of the panel in Meilisearch: every version of every language in one place. It is created on first use.
internal sealed class EditorialIndex(MeilisearchEngine engine, IOptions<MeilisearchOptions> options, ILogger<EditorialIndex> logger)
{
    private const string PrimaryKey = "id";
    private static readonly string[] Searchable = ["title", "summary", "tagNames", "body"];
    private static readonly string[] Filterable = ["kind"];
    private volatile bool _ensured;

    private string Uid => options.Value.IndexPrefix + "editorial";

    public async Task AddAsync(IReadOnlyList<EditorialDocument> documents, CancellationToken ct)
    {
        if (documents.Count == 0) return;
        try
        {
            var client = engine.Client();
            await EnsureAsync(client, ct);
            await engine.WaitAsync(client, await client.Index(Uid).AddDocumentsAsync(documents, PrimaryKey, ct), ct);
        }
        catch (MeilisearchApiError e)
        {
            _ensured = false;
            throw new SearchIndexingException($"Silnik odrzucił zmianę indeksu {Uid} ({e.Code}).", e);
        }
    }

    /// <summary>The versions of the given kind that hold every word of the text, the best first.</summary>
    public async Task<IReadOnlyList<Guid>> FindAsync(SubjectKind kind, string text, int atMost, CancellationToken ct)
    {
        try
        {
            var client = engine.Client();
            await EnsureAsync(client, ct);
            var found = await client.Index(Uid).SearchAsync<Hit>(text, new SearchQuery
            {
                Filter = $"kind = {EnumText.ToText(kind)}",
                Limit = atMost,
                AttributesToRetrieve = [PrimaryKey],
                MatchingStrategy = "all",
            }, ct);
            return [.. found.Hits.Select(hit => Guid.TryParse(hit.Id, out var id) ? id : (Guid?)null).OfType<Guid>()];
        }
        catch (MeilisearchApiError e)
        {
            _ensured = false;
            logger.LogError(e, "Silnik wyszukiwania odrzucił zapytanie do {Index} kodem {Code}.", Uid, e.Code);
            throw new SearchUnavailableException($"Silnik wyszukiwania odrzucił zapytanie ({e.Code}).", e);
        }
    }

    /// <summary>A page of what the index holds, in its own order.</summary>
    public async Task<IReadOnlyList<Held>> ListAsync(int offset, int limit, CancellationToken ct)
    {
        try
        {
            var client = engine.Client();
            await EnsureAsync(client, ct);
            var page = await client.Index(Uid).GetDocumentsAsync<Held>(new DocumentsQuery { Offset = offset, Limit = limit, Fields = [PrimaryKey, "kind"] }, ct);
            return [.. page.Results];
        }
        catch (MeilisearchApiError e)
        {
            _ensured = false;
            throw new SearchUnavailableException($"Silnik wyszukiwania odrzucił odczyt indeksu {Uid} ({e.Code}).", e);
        }
    }

    public async Task RemoveAsync(IReadOnlyList<string> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return;
        try
        {
            var client = engine.Client();
            await engine.WaitAsync(client, await client.Index(Uid).DeleteDocumentsAsync(ids, ct), ct);
        }
        catch (MeilisearchApiError e)
        {
            _ensured = false;
            throw new SearchIndexingException($"Silnik odrzucił zmianę indeksu {Uid} ({e.Code}).", e);
        }
    }

    private async Task EnsureAsync(MeilisearchClient client, CancellationToken ct)
    {
        if (_ensured) return;
        var created = await client.CreateIndexAsync(Uid, PrimaryKey, ct);
        await engine.WaitAsync(client, created, ct, tolerated: MeilisearchEngine.IndexAlreadyExists);
        var settings = new Settings
        {
            SearchableAttributes = Searchable,
            FilterableAttributes = [.. Filterable.Select(a => new FilterableAttribute { Attribute = a })],
        };
        await engine.WaitAsync(client, await client.Index(Uid).UpdateSettingsAsync(settings, ct), ct);
        _ensured = true;
    }

    internal sealed class Held
    {
        [JsonPropertyName(PrimaryKey)] public string Id { get; set; } = "";
        [JsonPropertyName("kind")] public string? Kind { get; set; }
    }

    private sealed class Hit
    {
        [JsonPropertyName(PrimaryKey)] public string? Id { get; set; }
    }
}
