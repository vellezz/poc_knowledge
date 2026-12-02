using System.Net.Http.Json;
using System.Text.Json;

namespace Materials.IntegrationTests.Infrastructure;

public static class VersionWorkflow
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid versionId, string action, string? comment = null)
        => client.PostAsJsonAsync($"{Routes.Editorial.Versions}/{versionId}/{action}", new { comment }, Ct);

    public static async Task<HttpResponseMessage> TransitionAsync(HttpClient client, Guid versionId, string to, string? comment = null)
    {
        var action = to switch
        {
            "in_review" => Routes.Editorial.VersionActions.Submit,
            "approved" => Routes.Editorial.VersionActions.Approve,
            "published" => Routes.Editorial.VersionActions.Publish,
            "withdrawn" => Routes.Editorial.VersionActions.Withdraw,
            "draft" => await IsInReviewAsync(client, versionId) ? Routes.Editorial.VersionActions.Reject : Routes.Editorial.VersionActions.SendBack,
            _ => throw new ArgumentOutOfRangeException(nameof(to), to, "Nieznany stan docelowy."),
        };
        return await PostAsync(client, versionId, action, comment);
    }

    private static async Task<bool> IsInReviewAsync(HttpClient client, Guid versionId)
    {
        using var response = await client.GetAsync($"{Routes.Editorial.Versions}/{versionId}", Ct);
        return response.IsSuccessStatusCode
               && (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("state").GetString() == "in_review";
    }
}
