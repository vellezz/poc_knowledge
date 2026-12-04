using System.Text.Json.Serialization;
using Materials.Domain.Codes;
using Materials.Infrastructure.Search.Lemmas;
using Meilisearch;
using Meilisearch.QueryParameters;

namespace Materials.Infrastructure.Search.Engine;

internal sealed class IndexWrites(MeilisearchEngine engine, IndexProvisioning provisioning, LemmatizerRegistry lemmatizers)
{
    private const int DocumentPage = 1000;

    public async Task EnsureIndexAsync(LanguageCode language, CancellationToken ct)
    {
        var uid = engine.IndexUid(language);
        await WriteAsync(uid, client => provisioning.EnsureAsync(client, uid, ct));
    }

    public async Task AddAsync(LanguageCode language, IReadOnlyList<SearchDocument> documents, CancellationToken ct)
    {
        var uid = engine.IndexUid(language);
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
            await provisioning.EnsureAsync(client, uid, ct);
            var lemmatizer = lemmatizers.For(language);
            var task = await client.Index(uid).AddDocumentsAsync(
                documents.Select(d => IndexedDocument.From(d, lemmatizer)), IndexSettings.PrimaryKey, ct);
            await engine.WaitAsync(client, task, ct);
        });
    }

    public async Task RemoveAsync(LanguageCode language, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
    {
        var uid = engine.IndexUid(language);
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
            catch (MeilisearchApiError e) when (e.Code == MeilisearchEngine.IndexNotFound)
            {
                return; // brak indeksu = brak dokumentów; usuwanie indeksu nie zakłada
            }

            await engine.WaitAsync(client, task, ct, tolerated: MeilisearchEngine.IndexNotFound);
        });
    }

    public async Task<IReadOnlyList<Guid>> ListIdsAsync(LanguageCode language, CancellationToken ct)
    {
        var uid = engine.IndexUid(language);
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

    private async Task WriteAsync(string uid, Func<MeilisearchClient, Task> write)
    {
        try
        {
            await write(engine.Client());
        }
        catch (MeilisearchApiError e)
        {
            provisioning.Forget(uid);
            throw new SearchIndexingException($"Silnik odrzucił zmianę indeksu {uid} ({e.Code}).", e);
        }
    }

    private sealed class DocumentId
    {
        [JsonPropertyName("contentId")] public string? ContentId { get; set; }
    }
}
