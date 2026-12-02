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
