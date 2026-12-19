using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Admin.Bff.Tests.Http;

/// <summary>What the panel in the browser needs besides the routes of the services: CORS and addresses of files.</summary>
public class PanelTests
{
    private const string Panel = "https://panel.test";

    private static readonly (string, string)[] Allowed = [("Cors:AllowedOrigins:0", Panel)];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/v1/materials/editorial/versions/6f9619ff-8b86-d011-b42d-00cf4fc964ff");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "PUT");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type,if-match");
        return request;
    }

    [Fact]
    public async Task A_preflight_of_the_panel_needs_no_token_and_allows_the_save()
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK, "{}");
        await using var bff = new BffHost(stub, Allowed);

        using var response = await bff.ClientWithToken(null).SendAsync(Preflight(Panel), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal(Panel);
        response.Headers.GetValues("Access-Control-Allow-Methods").Should().Equal("PUT");
        response.Headers.GetValues("Access-Control-Allow-Headers").Single().Should().Contain("if-match");
        stub.Calls.Should().Be(0);
    }

    [Fact]
    public async Task An_answer_and_a_refusal_are_readable_by_the_panel()
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, """{"items":[]}"""), Allowed);

        foreach (var (client, status) in new[] { (bff.Client(), HttpStatusCode.OK), (bff.ClientWithToken(null), HttpStatusCode.Unauthorized) })
        {
            client.DefaultRequestHeaders.Add("Origin", Panel);
            using var response = await client.GetAsync("/v1/media", Ct);
            response.StatusCode.Should().Be(status);
            response.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal(Panel);
        }
    }

    [Fact]
    public async Task Another_origin_and_a_host_without_the_setting_get_no_cors()
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"), Allowed);
        await using var bare = new BffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"));

        (await bff.ClientWithToken(null).SendAsync(Preflight("https://obcy.test"), Ct)).Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
        (await bare.ClientWithToken(null).SendAsync(Preflight(Panel), Ct)).Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Theory]
    [InlineData("", "http://localhost/v1/media/content/a.png?signature=s")]
    [InlineData("https://bff.example/admin", "https://bff.example/admin/v1/media/content/a.png?signature=s")]
    public async Task Resolve_gives_the_files_of_a_share_as_addresses_of_this_bff(string publicBaseUrl, string expected)
    {
        var stub = StubDownstream.Json(HttpStatusCode.OK,
            """{"items":[{"code":"1vBzKnY4HTEUe0WykeWiuJ","kind":"image","contentType":"image/png","sizeBytes":3,"url":"v1/media/content/a.png?signature=s","expiresAt":"2026-12-07T12:00:00+00:00"},{"code":"6S6bAaG6dtF922BhSz6cFQ","kind":"image","contentType":"image/png","sizeBytes":3,"url":"https://s3.test/b.png","expiresAt":"2026-12-07T12:00:00+00:00"}],"missing":[]}""");
        await using var bff = new BffHost(stub, ("PublicBaseUrl", publicBaseUrl));

        using var response = await bff.Client().PostAsJsonAsync("/v1/media/resolve", new { codes = new[] { "1vBzKnY4HTEUe0WykeWiuJ" }, language = "pl", purpose = "view" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Last.Uri.AbsolutePath.Should().Be("/v1/media/resolve");
        stub.Last.Body.Should().Contain("1vBzKnY4HTEUe0WykeWiuJ").And.Contain("\"view\"");
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("url").GetString())
            .Should().Equal(expected, "https://s3.test/b.png");
    }
}
