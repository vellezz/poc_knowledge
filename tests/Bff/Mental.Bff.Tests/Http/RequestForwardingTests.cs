using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Mental.Bff.Tests.Http;

public class RequestForwardingTests
{
    private const string Page = """{"items":[],"nextCursor":null}""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Dictionary<string, string> Query(RecordedRequest request)
        => QueryHelpers.ParseQuery(request.Uri.Query).ToDictionary(p => p.Key, p => p.Value.ToString());

    [Fact]
    public async Task A_list_goes_to_the_catalog_with_the_fixed_experience_the_accept_language_and_the_client_filters()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, Page);
        await using var bff = new BffHost(downstream);

        var response = await bff.Client("pl").GetAsync("/v1/materials/contents?type=article&tag=sleep&limit=5&experience=fizjo&language=en", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        downstream.Last.Uri.AbsolutePath.Should().Be("/v1/catalog/contents");
        Query(downstream.Last).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["experience"] = "mental", ["language"] = "pl", ["type"] = "article", ["tag"] = "sleep", ["limit"] = "5",
        });
    }

    [Fact]
    public async Task A_search_passes_the_kind_and_the_other_filters_to_the_catalog()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, Page);
        await using var bff = new BffHost(downstream);

        var response = await bff.Client("pl").GetAsync("/v1/materials/search?q=sen&kind=course&tag=sleep&limit=5", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        downstream.Last.Uri.AbsolutePath.Should().Be("/v1/catalog/search");
        Query(downstream.Last).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["experience"] = "mental", ["language"] = "pl", ["q"] = "sen", ["kind"] = "course", ["tag"] = "sleep", ["limit"] = "5",
        });
    }

    [Theory]
    [InlineData("/v1/materials/contents/6f9619ff-8b86-d011-b42d-00cf4fc964ff", "/v1/catalog/contents/6f9619ff-8b86-d011-b42d-00cf4fc964ff")]
    [InlineData("/v1/materials/contents/6f9619ff-8b86-d011-b42d-00cf4fc964ff/offline", "/v1/catalog/contents/6f9619ff-8b86-d011-b42d-00cf4fc964ff/offline")]
    [InlineData("/v1/materials/courses", "/v1/catalog/courses")]
    [InlineData("/v1/materials/references?kind=quiz&code=q1", "/v1/catalog/references")]
    [InlineData("/v1/materials/search?q=sen", "/v1/catalog/search")]
    [InlineData("/v1/materials/search/suggest?q=se", "/v1/catalog/search/suggest")]
    [InlineData("/v1/materials/sync?since=2026-01-01", "/v1/catalog/sync")]
    [InlineData("/v1/materials/me/favorites", "/v1/me/favorites")]
    [InlineData("/v1/materials/me/history?status=started", "/v1/me/history")]
    [InlineData("/v1/materials/me/continue", "/v1/me/continue")]
    [InlineData("/v1/materials/me/courses", "/v1/me/courses")]
    [InlineData("/v1/materials/me/courses/6f9619ff-8b86-d011-b42d-00cf4fc964ff", "/v1/me/courses/6f9619ff-8b86-d011-b42d-00cf4fc964ff")]
    [InlineData("/v1/materials/me/contents/6f9619ff-8b86-d011-b42d-00cf4fc964ff/state", "/v1/me/contents/6f9619ff-8b86-d011-b42d-00cf4fc964ff/state")]
    [InlineData("/v1/materials/me/courses/6f9619ff-8b86-d011-b42d-00cf4fc964ff/state", "/v1/me/courses/6f9619ff-8b86-d011-b42d-00cf4fc964ff/state")]
    public async Task Every_reader_read_maps_to_its_service_path_with_experience_and_language(string bffPath, string servicePath)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.NotFound, """{"status":404,"code":"not_found"}""", "application/problem+json");
        await using var bff = new BffHost(downstream);

        await bff.Client("en").GetAsync(bffPath, Ct);

        downstream.Last.Uri.AbsolutePath.Should().Be(servicePath);
        Query(downstream.Last).Should().Contain("experience", "mental").And.Contain("language", "en");
    }

    [Theory]
    [InlineData("pl, en")]
    [InlineData("PL")]
    [InlineData("pl;q=0.9")]
    [InlineData(null)]
    public async Task An_accept_language_that_is_not_one_code_sends_an_empty_language_for_the_service_to_reject(string? acceptLanguage)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.BadRequest, """{"status":400,"code":"invalid_language"}""", "application/problem+json");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client(acceptLanguage).GetAsync("/v1/materials/contents", Ct);

        Query(downstream.Last).Should().Contain("language", "");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("invalid_language");
    }

    [Fact]
    public async Task The_authorization_header_reaches_the_service_unchanged()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, Page);
        await using var bff = new BffHost(downstream);
        var token = TestTokens.For("user-42");

        await bff.ClientWithToken(token).GetAsync("/v1/materials/me/favorites", Ct);

        downstream.Last.Authorization.Should().Be("Bearer " + token);
        Query(downstream.Last).Keys.Should().NotContain(["sub", "userId"]);
    }

    [Fact]
    public async Task Events_are_posted_with_the_fixed_experience_and_without_language()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"results":[]}""");
        await using var bff = new BffHost(downstream);
        var eventId = Guid.NewGuid();

        var response = await bff.Client().PostAsJsonAsync("/v1/materials/me/events",
            new { events = new[] { new { clientEventId = eventId, type = "opened", occurredAt = "2026-12-01T10:00:00Z" } } }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        downstream.Last.Method.Should().Be(HttpMethod.Post);
        downstream.Last.Uri.AbsolutePath.Should().Be("/v1/me/events");
        Query(downstream.Last).Should().BeEquivalentTo(new Dictionary<string, string> { ["experience"] = "mental" });
        downstream.Last.Body.Should().Contain(eventId.ToString()).And.Contain("\"type\":\"opened\"");
    }

    [Fact]
    public async Task A_batch_is_posted_to_the_catalog_with_its_ids()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, "[]");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync("/v1/materials/contents/batch", new { ids = new[] { Guid.Parse("6f9619ff-8b86-d011-b42d-00cf4fc964ff") } }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        downstream.Last.Uri.AbsolutePath.Should().Be("/v1/catalog/contents/batch");
        downstream.Last.Body.Should().Contain("\"ids\":[\"6f9619ff-8b86-d011-b42d-00cf4fc964ff\"]");
    }
}
