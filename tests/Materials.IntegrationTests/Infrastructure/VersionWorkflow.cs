using System.Net.Http.Json;

namespace Materials.IntegrationTests.Infrastructure;

public static class VersionWorkflow
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> TransitionAsync(HttpClient client, Guid versionId, string to, string? comment = null)
        => client.PostAsJsonAsync($"{Routes.Editorial.Versions}/{versionId}/transitions", new { to, comment }, Ct);
}
