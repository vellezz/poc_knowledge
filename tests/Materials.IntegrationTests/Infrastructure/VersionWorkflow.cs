using System.Net.Http.Json;
using System.Text.Json;

namespace Materials.IntegrationTests.Infrastructure;

public static class VersionWorkflow
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid versionId, string action, string? comment = null)
        => PostAsync(client, Routes.Editorial.Versions, versionId, action, comment);

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, string versions, Guid versionId, string action, string? comment = null)
        => client.PostAsJsonAsync($"{versions}/{versionId}/transitions", new { action, comment }, Ct);

    public static Task<HttpResponseMessage> TransitionAsync(HttpClient client, Guid versionId, string to, string? comment = null)
        => TransitionAsync(client, Routes.Editorial.Versions, versionId, to, comment);

    // Picks the workflow action that leads to the given state; "draft" is a reject from review and a send-back otherwise.
    public static async Task<HttpResponseMessage> TransitionAsync(HttpClient client, string versions, Guid versionId, string to, string? comment = null)
    {
        var action = to switch
        {
            "in_review" => Routes.Editorial.VersionActions.Submit,
            "approved" => Routes.Editorial.VersionActions.Approve,
            "published" => Routes.Editorial.VersionActions.Publish,
            "withdrawn" => Routes.Editorial.VersionActions.Withdraw,
            "draft" => await IsInReviewAsync(client, versions, versionId) ? Routes.Editorial.VersionActions.Reject : Routes.Editorial.VersionActions.SendBack,
            _ => throw new ArgumentOutOfRangeException(nameof(to), to, "Nieznany stan docelowy."),
        };
        return await PostAsync(client, versions, versionId, action, comment);
    }

    private static async Task<bool> IsInReviewAsync(HttpClient client, string versions, Guid versionId)
    {
        using var response = await client.GetAsync($"{versions}/{versionId}", Ct);
        return response.IsSuccessStatusCode
               && (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("state").GetString() == "in_review";
    }
}
