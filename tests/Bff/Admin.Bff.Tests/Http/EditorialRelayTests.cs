using System.Net;
using System.Net.Http.Json;
using Admin.Bff.Tests.Infrastructure;

namespace Admin.Bff.Tests.Http;

/// <summary>
/// BFF panelu: <c>/v1/materials/editorial/…</c> odwzorowuje <c>/v1/editorial/…</c> serwisu bez experience i bez języka
/// z nagłówka (<c>language</c> listy to zwykły filtr). <c>ETag</c> i <c>If-Match</c> wersji przechodzą bez zmian, statusy
/// 201/204 i problemy serwisu też; zapis nie jest ponawiany.
/// </summary>
public class EditorialRelayTests
{
    private const string VersionId = "6f9619ff-8b86-d011-b42d-00cf4fc964ff";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/v1/materials/editorial/contents?state=draft&language=pl", "/v1/editorial/contents", "?state=draft&language=pl")]
    [InlineData("/v1/materials/editorial/courses?q=sen", "/v1/editorial/courses", "?q=sen")]
    [InlineData("/v1/materials/editorial/experiences", "/v1/editorial/experiences", "")]
    [InlineData("/v1/materials/editorial/languages", "/v1/editorial/languages", "")]
    [InlineData("/v1/materials/editorial/tags/sleep/pl", "/v1/editorial/tags/sleep/pl", "")]
    [InlineData("/v1/materials/editorial/terms?language=en&limit=5", "/v1/editorial/terms", "?language=en&limit=5")]
    [InlineData("/v1/materials/editorial/persons/kowalski/pl", "/v1/editorial/persons/kowalski/pl", "")]
    [InlineData("/v1/materials/editorial/review-due?before=2027-01-01", "/v1/editorial/review-due", "?before=2027-01-01")]
    [InlineData("/v1/materials/editorial/where-used?kind=term&code=sen", "/v1/editorial/where-used", "?kind=term&code=sen")]
    [InlineData("/v1/materials/editorial/versions/" + VersionId + "/workflow-log", "/v1/editorial/versions/" + VersionId + "/workflow-log", "")]
    [InlineData("/v1/materials/editorial/course-versions/" + VersionId, "/v1/editorial/course-versions/" + VersionId, "")]
    public async Task Reads_map_to_the_editorial_service_path_with_only_the_client_query(string bffPath, string servicePath, string query)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.NotFound, """{"status":404,"code":"not_found"}""", "application/problem+json");
        await using var bff = new AdminBffHost(downstream);
        var client = bff.Client();
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "de");

        var response = await client.GetAsync(bffPath, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        downstream.Last.Uri.AbsolutePath.Should().Be(servicePath);
        downstream.Last.Uri.Query.Should().Be(query);
    }

    [Fact]
    public async Task The_version_etag_passes_through_and_if_match_reaches_the_service_unchanged()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"id":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","title":"t"}""", etag: "\"AAAAAAAAB9E=\"");
        await using var bff = new AdminBffHost(downstream);
        var client = bff.Client();

        var read = await client.GetAsync($"/v1/materials/editorial/versions/{VersionId}", Ct);
        using var save = new HttpRequestMessage(HttpMethod.Put, $"/v1/materials/editorial/versions/{VersionId}")
        {
            Content = JsonContent.Create(new { title = "Nowy tytul" }),
        };
        save.Headers.TryAddWithoutValidation("If-Match", read.Headers.ETag!.Tag);
        var saved = await client.SendAsync(save, Ct);

        read.Headers.ETag.Tag.Should().Be("\"AAAAAAAAB9E=\"");
        saved.StatusCode.Should().Be(HttpStatusCode.OK);
        saved.Headers.ETag!.Tag.Should().Be("\"AAAAAAAAB9E=\"");
        downstream.Last.Method.Should().Be(HttpMethod.Put);
        downstream.Last.IfMatch.Should().Be("\"AAAAAAAAB9E=\"");
        downstream.Last.Body.Should().Contain("\"title\":\"Nowy tytul\"");
    }

    [Fact]
    public async Task A_missing_if_match_is_left_for_the_service_to_answer_428()
    {
        var problem = """{"status":428,"code":"if_match_required"}""";
        var downstream = StubDownstream.Json((HttpStatusCode)428, problem, "application/problem+json");
        await using var bff = new AdminBffHost(downstream);

        var response = await bff.Client().PutAsJsonAsync($"/v1/materials/editorial/versions/{VersionId}", new { title = "t" }, Ct);

        response.StatusCode.Should().Be((HttpStatusCode)428);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(problem);
        downstream.Last.IfMatch.Should().BeNull();
    }

    [Fact]
    public async Task A_created_content_is_201_with_the_service_body()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.Created, """{"id":"6f9619ff-8b86-d011-b42d-00cf4fc964ff"}""");
        await using var bff = new AdminBffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync("/v1/materials/editorial/contents", new { slug = "sen", type = "article" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain(VersionId);
        downstream.Last.Uri.AbsolutePath.Should().Be("/v1/editorial/contents");
        downstream.Last.Body.Should().Contain("\"slug\":\"sen\"");
    }

    public static TheoryData<string, string, string, string> Creations => new()
    {
        { "/v1/materials/editorial/contents", "/v1/editorial/contents/" + VersionId, "/v1/materials/editorial/contents/" + VersionId, """{"slug":"sen","type":"article"}""" },
        { "/v1/materials/editorial/contents/" + VersionId + "/versions", "/v1/editorial/versions/" + VersionId, "/v1/materials/editorial/versions/" + VersionId, """{"language":"pl"}""" },
        { "/v1/materials/editorial/courses/" + VersionId + "/versions", "/v1/editorial/course-versions/" + VersionId, "/v1/materials/editorial/course-versions/" + VersionId, """{"language":"pl"}""" },
    };

    [Theory]
    [MemberData(nameof(Creations))]
    public async Task A_201_carries_the_location_of_the_created_resource_in_the_bff(string bffPath, string serviceLocation, string bffLocation, string body)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.Created, $$"""{"id":"{{VersionId}}"}""", location: serviceLocation);
        await using var bff = new AdminBffHost(downstream);

        var response = await bff.Client().PostAsync(bffPath, new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be(bffLocation);
    }

    [Fact]
    public async Task An_upsert_201_points_at_the_same_bff_path()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.Created, """{"code":"sleep","language":"pl","name":"Sen"}""", location: "/v1/editorial/tags/sleep/pl");
        await using var bff = new AdminBffHost(downstream);

        var response = await bff.Client().PutAsJsonAsync("/v1/materials/editorial/tags/sleep/pl", new { name = "Sen" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be("/v1/materials/editorial/tags/sleep/pl");
    }

    [Fact]
    public async Task Null_members_of_an_editorial_response_survive()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK,
            $$"""{"id":"{{VersionId}}","title":"t","summary":null,"publishedAt":null,"reviewDueAt":null}""", etag: "\"AAAAAAAAB9E=\"");
        await using var bff = new AdminBffHost(downstream);

        var response = await bff.Client().GetAsync($"/v1/materials/editorial/versions/{VersionId}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        foreach (var member in new[] { "summary", "publishedAt", "reviewDueAt" })
            json.RootElement.GetProperty(member).ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, member);
    }

    [Fact]
    public async Task A_create_without_a_required_member_still_reaches_the_service_for_its_422()
    {
        var problem = """{"status":422,"code":"validation_failed","errors":[{"code":"slug_required","message":"m","field":"slug"}]}""";
        var downstream = StubDownstream.Json(HttpStatusCode.UnprocessableEntity, problem, "application/problem+json");
        await using var bff = new AdminBffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync("/v1/materials/editorial/contents", new { type = "article" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(problem);
        downstream.Calls.Should().Be(1);
    }

    [Fact]
    public async Task A_delete_is_204_without_body()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.NoContent, "");
        await using var bff = new AdminBffHost(downstream);

        var response = await bff.Client().DeleteAsync("/v1/materials/editorial/tags/sleep/pl", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().BeEmpty();
        downstream.Last.Method.Should().Be(HttpMethod.Delete);
    }

    [Fact]
    public async Task A_422_with_errors_passes_through_unchanged()
    {
        var problem = """{"status":422,"code":"validation_failed","errors":[{"code":"title_required","message":"m","field":"title"}]}""";
        await using var bff = new AdminBffHost(StubDownstream.Json(HttpStatusCode.UnprocessableEntity, problem, "application/problem+json"));

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/versions/{VersionId}/publish", new { }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(problem);
    }

    [Fact]
    public async Task A_failing_write_reaches_the_service_once_and_is_503()
    {
        var downstream = new StubDownstream(_ => throw new HttpRequestException("Connection refused"));
        await using var bff = new AdminBffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/versions/{VersionId}/submit", new { }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"downstream.unavailable\"");
        downstream.Calls.Should().Be(1);
    }

    [Fact]
    public async Task A_token_for_a_reader_bff_is_401()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, "{}");
        await using var bff = new AdminBffHost(downstream);
        var client = bff.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", TestTokens.For("mental-bff", TestTokens.ServiceAudience));

        var response = await client.GetAsync("/v1/materials/editorial/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        downstream.Calls.Should().Be(0);
    }
}
