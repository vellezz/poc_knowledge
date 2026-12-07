using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Fizjo.Bff.Tests.Http;

public class ExperienceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Dictionary<string, string> Query(RecordedRequest request)
        => QueryHelpers.ParseQuery(request.Uri.Query).ToDictionary(p => p.Key, p => p.Value.ToString());

    private const string Id = "6f9619ff-8b86-d011-b42d-00cf4fc964ff";

    [Theory]
    [InlineData("GET", "/v1/materials/contents", "/v1/catalog/contents")]
    [InlineData("GET", "/v1/materials/contents/" + Id, "/v1/catalog/contents/" + Id)]
    [InlineData("POST", "/v1/materials/contents/batch", "/v1/catalog/contents/batch")]
    [InlineData("GET", "/v1/materials/contents/" + Id + "/offline", "/v1/catalog/contents/" + Id + "/offline")]
    [InlineData("GET", "/v1/materials/courses", "/v1/catalog/courses")]
    [InlineData("GET", "/v1/materials/courses/" + Id, "/v1/catalog/courses/" + Id)]
    [InlineData("GET", "/v1/materials/references", "/v1/catalog/references")]
    [InlineData("GET", "/v1/materials/search", "/v1/catalog/search")]
    [InlineData("GET", "/v1/materials/search/suggest", "/v1/catalog/search/suggest")]
    [InlineData("GET", "/v1/materials/sync", "/v1/catalog/sync")]
    [InlineData("GET", "/v1/materials/me/favorites", "/v1/me/favorites")]
    [InlineData("GET", "/v1/materials/me/history", "/v1/me/history")]
    [InlineData("GET", "/v1/materials/me/continue", "/v1/me/continue")]
    [InlineData("GET", "/v1/materials/me/contents/" + Id + "/state", "/v1/me/contents/" + Id + "/state")]
    [InlineData("GET", "/v1/materials/me/courses", "/v1/me/courses")]
    [InlineData("GET", "/v1/materials/me/courses/" + Id, "/v1/me/courses/" + Id)]
    [InlineData("GET", "/v1/materials/me/courses/" + Id + "/state", "/v1/me/courses/" + Id + "/state")]
    public async Task Every_reader_path_carries_the_fixed_fizjo_experience_and_the_accept_language(string method, string bffPath, string servicePath)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.NotFound, """{"status":404,"code":"not_found"}""", "application/problem+json");
        await using var bff = new BffHost(downstream);
        var client = bff.Client("de");

        var response = method == "POST"
            ? await client.PostAsJsonAsync(bffPath + "?experience=mental", new { ids = new[] { Guid.Parse(Id) } }, Ct)
            : await client.GetAsync(bffPath + "?experience=mental", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        downstream.Last.Uri.AbsolutePath.Should().Be(servicePath);
        Query(downstream.Last).Should().Contain("experience", "fizjo").And.Contain("language", "de");
    }

    [Fact]
    public async Task Events_carry_the_fixed_fizjo_experience()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"results":[]}""");
        await using var bff = new BffHost(downstream);

        await bff.Client().PostAsJsonAsync("/v1/materials/me/events?experience=mental", new { events = Array.Empty<object>() }, Ct);

        downstream.Last.Uri.AbsolutePath.Should().Be("/v1/me/events");
        Query(downstream.Last).Should().BeEquivalentTo(new Dictionary<string, string> { ["experience"] = "fizjo" });
    }

    [Fact]
    public async Task An_event_without_occurred_at_reaches_the_service_as_null_and_the_service_answer_is_relayed()
    {
        var problem = """{"status":400,"code":"invalid_batch"}""";
        var downstream = StubDownstream.Json(HttpStatusCode.BadRequest, problem, "application/problem+json");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync("/v1/materials/me/events",
            new { events = new[] { new { clientEventId = Id, type = "opened" } } }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(problem);
        downstream.Last.Body.Should().Contain("\"occurredAt\":null");
    }

    [Fact]
    public async Task A_token_for_the_mental_bff_is_401()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, "{}");
        await using var bff = new BffHost(downstream);

        var response = await bff.ClientWithToken(TestTokens.For("user-1", "mental-bff", TestTokens.ServiceAudience)).GetAsync("/v1/materials/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        downstream.Requests.Should().BeEmpty();
    }
}
