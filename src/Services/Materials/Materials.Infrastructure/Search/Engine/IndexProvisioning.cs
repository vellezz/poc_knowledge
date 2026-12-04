using System.Collections.Concurrent;
using Meilisearch;

namespace Materials.Infrastructure.Search.Engine;

// An index and its settings are created on first use and checked again after the engine refuses a request,
// so the service starts and stays ready while the engine is down.
internal sealed class IndexProvisioning(MeilisearchEngine engine)
{
    private readonly ConcurrentDictionary<string, bool> _ensured = new(StringComparer.Ordinal);

    public Task EnsureOnceAsync(MeilisearchClient client, string uid, CancellationToken ct)
        => _ensured.ContainsKey(uid) ? Task.CompletedTask : EnsureAsync(client, uid, ct);

    public async Task EnsureAsync(MeilisearchClient client, string uid, CancellationToken ct)
    {
        Settings? current = null;
        try
        {
            current = await client.Index(uid).GetSettingsAsync(ct);
        }
        catch (MeilisearchApiError e) when (e.Code == MeilisearchEngine.IndexNotFound)
        {
            var created = await client.CreateIndexAsync(uid, IndexSettings.PrimaryKey, ct);
            await engine.WaitAsync(client, created, ct, tolerated: MeilisearchEngine.IndexAlreadyExists);
        }

        if (current is null || !IndexSettings.Match(current))
        {
            var updated = await client.Index(uid).UpdateSettingsAsync(IndexSettings.Desired(), ct);
            await engine.WaitAsync(client, updated, ct);
        }

        _ensured[uid] = true;
    }

    public void Forget(string uid) => _ensured.TryRemove(uid, out _);
}
