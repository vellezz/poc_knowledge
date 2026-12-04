using Materials.Domain.Codes;
using Meilisearch;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Search.Engine;

// How the service reaches the engine: a client, the name of a language's index and the wait for an engine task.
internal sealed class MeilisearchEngine(IHttpClientFactory httpClients, IOptions<MeilisearchOptions> options)
{
    public const string IndexNotFound = "index_not_found";
    public const string IndexAlreadyExists = "index_already_exists";

    public MeilisearchClient Client() => new(httpClients.CreateClient(MeilisearchIndex.HttpClientName), options.Value.ApiKey);

    public string IndexUid(LanguageCode language) => options.Value.IndexPrefix + language.Value;

    public async Task WaitAsync(MeilisearchClient client, TaskInfo task, CancellationToken ct, string? tolerated = null)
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
}
