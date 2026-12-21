using System.Text.Json;
using System.Net;
using System.Net.Http.Json;

namespace Admin.Bff.Tests.Http;

public class EditorialRelayTests
{
    private const string VersionId = "6f9619ff-8b86-d011-b42d-00cf4fc964ff";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/v1/materials/editorial/contents?state=draft&language=pl", "/v1/editorial/contents", "?state=draft&language=pl")]
    [InlineData("/v1/materials/editorial/contents?type=audio&experience=mental&tag=sen", "/v1/editorial/contents", "?type=audio&experience=mental&tag=sen")]
    [InlineData("/v1/materials/editorial/contents?stale=true&reviewOverdue=true&todo=true", "/v1/editorial/contents", "?stale=True&reviewOverdue=True&todo=True")]
    [InlineData("/v1/materials/editorial/contents/counts", "/v1/editorial/contents/counts", "")]
    [InlineData("/v1/materials/editorial/contents?q=sen&cursor=abc&limit=50&sort=title_desc&mine=true&deleted=true", "/v1/editorial/contents", "?q=sen&cursor=abc&limit=50&sort=title_desc&mine=True&deleted=True")]
    [InlineData("/v1/materials/editorial/contents/counts?language=pl&type=audio&experience=mental&tag=sen&q=sen&mine=true", "/v1/editorial/contents/counts", "?language=pl&type=audio&experience=mental&tag=sen&q=sen&mine=True")]
    [InlineData("/v1/materials/editorial/courses?state=published&cursor=abc&limit=25&sort=review&mine=true", "/v1/editorial/courses", "?state=published&cursor=abc&limit=25&sort=review&mine=True")]
    [InlineData("/v1/materials/editorial/courses/counts?language=pl&experience=mental&q=sen&mine=true", "/v1/editorial/courses/counts", "?language=pl&experience=mental&q=sen&mine=True")]
    [InlineData("/v1/materials/editorial/where-used/media?codes=a&codes=b", "/v1/editorial/where-used/media", "?codes=a&codes=b")]
    [InlineData("/v1/materials/editorial/courses?experience=mental&todo=false&q=sen", "/v1/editorial/courses", "?experience=mental&todo=False&q=sen")]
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
        await using var bff = new BffHost(downstream);
        var client = bff.Client("de");

        var response = await client.GetAsync(bffPath, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        downstream.Last.Uri.AbsolutePath.Should().Be(servicePath);
        downstream.Last.Uri.Query.Should().Be(query);
    }

    [Fact]
    public async Task The_version_etag_passes_through_and_if_match_reaches_the_service_unchanged()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"id":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","title":"t"}""", etag: "\"AAAAAAAAB9E=\"");
        await using var bff = new BffHost(downstream);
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
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PutAsJsonAsync($"/v1/materials/editorial/versions/{VersionId}", new { title = "t" }, Ct);

        response.StatusCode.Should().Be((HttpStatusCode)428);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(problem);
        downstream.Last.IfMatch.Should().BeNull();
    }

    [Fact]
    public async Task A_created_content_is_201_with_the_service_body()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.Created, """{"id":"6f9619ff-8b86-d011-b42d-00cf4fc964ff"}""");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync("/v1/materials/editorial/contents", new { type = "article" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain(VersionId);
        downstream.Last.Uri.AbsolutePath.Should().Be("/v1/editorial/contents");
        downstream.Last.Body.Should().Contain("\"type\":\"article\"");
    }

    public static TheoryData<string, string, string, string> Creations => new()
    {
        { "/v1/materials/editorial/contents", "/v1/editorial/contents/" + VersionId, "/v1/materials/editorial/contents/" + VersionId, """{"type":"article"}""" },
        { "/v1/materials/editorial/courses", "/v1/editorial/courses/" + VersionId, "/v1/materials/editorial/courses/" + VersionId, "" },
        { "/v1/materials/editorial/contents/" + VersionId + "/versions", "/v1/editorial/versions/" + VersionId, "/v1/materials/editorial/versions/" + VersionId, """{"language":"pl"}""" },
        { "/v1/materials/editorial/courses/" + VersionId + "/versions", "/v1/editorial/course-versions/" + VersionId, "/v1/materials/editorial/course-versions/" + VersionId, """{"language":"pl"}""" },
    };

    [Theory]
    [MemberData(nameof(Creations))]
    public async Task A_201_carries_the_location_of_the_created_resource_in_the_bff(string bffPath, string serviceLocation, string bffLocation, string body)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.Created, $$"""{"id":"{{VersionId}}"}""", location: serviceLocation);
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsync(bffPath, new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be(bffLocation);
    }

    [Fact]
    public async Task An_upsert_201_points_at_the_same_bff_path()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.Created, """{"code":"sleep","language":"pl","name":"Sen"}""", location: "/v1/editorial/tags/sleep/pl");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PutAsJsonAsync("/v1/materials/editorial/tags/sleep/pl", new { name = "Sen" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.Should().Be("/v1/materials/editorial/tags/sleep/pl");
    }

    [Fact]
    public async Task Null_members_of_an_editorial_response_survive()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK,
            $$"""{"id":"{{VersionId}}","title":"t","summary":null,"publishedAt":null,"reviewDueAt":null}""", etag: "\"AAAAAAAAB9E=\"");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().GetAsync($"/v1/materials/editorial/versions/{VersionId}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        foreach (var member in new[] { "summary", "publishedAt", "reviewDueAt" })
            json.RootElement.GetProperty(member).ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, member);
    }

    [Fact]
    public async Task A_create_without_a_required_member_still_reaches_the_service_for_its_422()
    {
        var problem = """{"status":422,"code":"validation_failed","errors":[{"code":"required","message":"m","field":"type"}]}""";
        var downstream = StubDownstream.Json(HttpStatusCode.UnprocessableEntity, problem, "application/problem+json");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync("/v1/materials/editorial/contents", new { }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(problem);
        downstream.Calls.Should().Be(1);
    }

    [Fact]
    public async Task A_delete_is_204_without_body()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.NoContent, "");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().DeleteAsync("/v1/materials/editorial/tags/sleep/pl", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().BeEmpty();
        downstream.Last.Method.Should().Be(HttpMethod.Delete);
    }

    [Fact]
    public async Task A_material_restored_from_the_bin_is_204()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.NoContent, "");
        await using var bff = new BffHost(downstream);
        var id = Guid.NewGuid();

        var response = await bff.Client().PostAsync($"/v1/materials/editorial/contents/{id}/restore", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        downstream.Last.Method.Should().Be(HttpMethod.Post);
        downstream.Last.Uri.AbsolutePath.Should().Be($"/v1/editorial/contents/{id}/restore");
    }

    [Fact]
    public async Task A_course_restored_from_the_bin_is_204()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.NoContent, "");
        await using var bff = new BffHost(downstream);
        var id = Guid.NewGuid();

        var response = await bff.Client().PostAsync($"/v1/materials/editorial/courses/{id}/restore", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        downstream.Last.Method.Should().Be(HttpMethod.Post);
        downstream.Last.Uri.AbsolutePath.Should().Be($"/v1/editorial/courses/{id}/restore");
    }

    [Theory]
    [InlineData("contents")]
    [InlineData("courses")]
    public async Task What_is_purged_from_the_bin_comes_back_as_the_service_said(string kind)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, """{"removed":2,"kept":1,"courses":["Kurs snu"]}""");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/{kind}/bin/purge", new { ids = new[] { Guid.NewGuid() } }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be("""{"removed":2,"kept":1,"courses":["Kurs snu"]}""");
        downstream.Last.Method.Should().Be(HttpMethod.Post);
        downstream.Last.Uri.AbsolutePath.Should().Be($"/v1/editorial/{kind}/bin/purge");
    }

    [Fact]
    public async Task A_duplicate_of_a_course_is_201_with_the_address_of_its_draft()
    {
        var (courseId, draftId) = (Guid.NewGuid(), Guid.NewGuid());
        var downstream = StubDownstream.Json(HttpStatusCode.Created, $$"""{"courseId":"{{courseId}}","versionId":"{{draftId}}"}""");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsync($"/v1/materials/editorial/course-versions/{VersionId}/duplicate", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.ToString().Should().EndWith($"/v1/materials/editorial/course-versions/{draftId}");
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("courseId").GetGuid().Should().Be(courseId);
        downstream.Last.Uri.AbsolutePath.Should().Be($"/v1/editorial/course-versions/{VersionId}/duplicate");
    }

    [Fact]
    public async Task A_duplicate_of_a_material_is_201_with_the_address_of_its_draft()
    {
        var (contentId, draftId) = (Guid.NewGuid(), Guid.NewGuid());
        var downstream = StubDownstream.Json(HttpStatusCode.Created, $$"""{"contentId":"{{contentId}}","versionId":"{{draftId}}"}""");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsync($"/v1/materials/editorial/versions/{VersionId}/duplicate", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.ToString().Should().EndWith($"/v1/materials/editorial/versions/{draftId}");
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("contentId").GetGuid().Should().Be(contentId);
        downstream.Last.Method.Should().Be(HttpMethod.Post);
        downstream.Last.Uri.AbsolutePath.Should().Be($"/v1/editorial/versions/{VersionId}/duplicate");
    }

    [Theory]
    [InlineData("versions")]
    [InlineData("course-versions")]
    public async Task A_confirmed_translation_is_204(string versions)
    {
        var downstream = StubDownstream.Json(HttpStatusCode.NoContent, "");
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsync($"/v1/materials/editorial/{versions}/{VersionId}/confirm-translation", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        downstream.Last.Method.Should().Be(HttpMethod.Post);
        downstream.Last.Uri.AbsolutePath.Should().Be($"/v1/editorial/{versions}/{VersionId}/confirm-translation");
    }

    [Fact]
    public async Task A_422_with_errors_passes_through_unchanged()
    {
        var problem = """{"status":422,"code":"validation_failed","errors":[{"code":"title_required","message":"m","field":"title"}]}""";
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.UnprocessableEntity, problem, "application/problem+json"));

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/versions/{VersionId}/transitions", new { action = "publish" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync(Ct)).Should().Be(problem);
    }

    [Fact]
    public async Task A_failing_write_reaches_the_service_once_and_is_503()
    {
        var downstream = new StubDownstream((_, _) => throw new HttpRequestException("Connection refused"));
        await using var bff = new BffHost(downstream);

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/versions/{VersionId}/transitions", new { action = "submit" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        downstream.Calls.Should().Be(1);
    }

    [Fact]
    public async Task A_token_for_a_reader_bff_is_401()
    {
        var downstream = StubDownstream.Json(HttpStatusCode.OK, "{}");
        await using var bff = new BffHost(downstream);
        var client = bff.ClientWithToken(TestTokens.For("user-1", "mental-bff", TestTokens.ServiceAudience));

        var response = await client.GetAsync("/v1/materials/editorial/contents", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        downstream.Calls.Should().Be(0);
    }
}
