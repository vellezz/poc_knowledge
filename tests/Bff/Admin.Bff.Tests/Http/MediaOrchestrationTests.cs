using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Admin.Bff.Tests.Http;

public class MediaOrchestrationTests
{
    private const string VersionId = "6f9619ff-8b86-d011-b42d-00cf4fc964ff";
    private const string Present = "1vBzKnY4HTEUe0WykeWiuJ";
    private const string Gone = "6S6bAaG6dtF922BhSz6cFQ";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StubDownstream Services(Func<HttpRequestMessage, HttpResponseMessage?> media, Func<HttpRequestMessage, HttpResponseMessage?> materials)
        => new((request, _) => Task.FromResult(
            (request.RequestUri!.Host == "media.test" ? media(request) : materials(request))
            ?? StubDownstream.Response(HttpStatusCode.NotFound, """{"status":404}""", "application/problem+json")));

    private static HttpResponseMessage Lookup(params string[] missing)
        => StubDownstream.Response(HttpStatusCode.OK, JsonSerializer.Serialize(new { found = Array.Empty<object>(), missing }));

    private static HttpResponseMessage LookupOfProcessing(params string[] missing)
        => StubDownstream.Response(HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            found = new[] { Found(Present, "ready"), Found("5RfaRXuFzQnGkfFCFAWgKL", "processing") },
            missing,
        }));

    private static object Found(string code, string status) => new { code, kind = "video", contentType = "video/mp4", sizeBytes = 3, status };

    private static HttpResponseMessage? Materials(HttpRequestMessage request) => request.RequestUri!.AbsolutePath switch
    {
        "/v1/editorial/versions/" + VersionId or "/v1/editorial/course-versions/" + VersionId =>
            StubDownstream.Response(HttpStatusCode.OK, $$"""{"id":"{{VersionId}}","mediaCodes":["{{Present}}","{{Gone}}"]}"""),
        "/v1/editorial/versions/" + VersionId + "/transitions" or "/v1/editorial/course-versions/" + VersionId + "/transitions" =>
            StubDownstream.Response(HttpStatusCode.OK, """{"state":"published"}"""),
        _ => null,
    };

    private static IEnumerable<RecordedRequest> To(StubDownstream stub, string host) => stub.Requests.Where(r => r.Uri.Host == host);

    [Theory]
    [InlineData("versions")]
    [InlineData("course-versions")]
    public async Task Publishing_a_version_that_points_at_a_missing_file_is_409_and_does_not_publish(string versions)
    {
        var stub = Services(_ => Lookup(Gone), Materials);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/{versions}/{VersionId}/transitions", new { action = "publish" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        problem.GetProperty("code").GetString().Should().Be("missing_media");
        problem.GetProperty("codes").EnumerateArray().Select(c => c.GetString()).Should().Equal(Gone);
        To(stub, "media.test").Single().Body.Should().Contain(Present).And.Contain(Gone);
        To(stub, "materials.test").Should().NotContain(r => r.Uri.AbsolutePath.EndsWith("/transitions", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("versions")]
    [InlineData("course-versions")]
    public async Task Publishing_a_version_with_a_file_that_is_not_ready_is_409_media_not_ready(string versions)
    {
        var stub = Services(_ => LookupOfProcessing(), Materials);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/{versions}/{VersionId}/transitions", new { action = "publish" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        problem.GetProperty("code").GetString().Should().Be("media_not_ready");
        problem.GetProperty("codes").EnumerateArray().Select(c => c.GetString()).Should().Equal("5RfaRXuFzQnGkfFCFAWgKL");
        To(stub, "materials.test").Should().NotContain(r => r.Uri.AbsolutePath.EndsWith("/transitions", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_missing_file_is_reported_before_one_that_is_not_ready()
    {
        await using var bff = new BffHost(Services(_ => LookupOfProcessing(Gone), Materials));

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/versions/{VersionId}/transitions", new { action = "publish" }, Ct);

        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString().Should().Be("missing_media");
    }

    [Fact]
    public async Task A_video_is_registered_through_the_bff()
    {
        var stub = Services(_ => StubDownstream.Response(HttpStatusCode.Created, $$"""{"code":"{{Present}}","uploadUrl":"https://tus.test/v1"}"""), _ => null);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().PostAsJsonAsync($"/v1/media/videos?courseId={VersionId}",
            new { fileName = "film.mp4", contentType = "video/mp4", sizeBytes = 5_000_000_000 }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.ToString().Should().Be($"/v1/media/{Present}");
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("uploadUrl").GetString().Should().Be("https://tus.test/v1");
        stub.Last.Uri.PathAndQuery.Should().Be($"/v1/media/videos?courseId={VersionId}");
        stub.Last.Body.Should().Contain("5000000000").And.Contain("film.mp4");
    }

    [Fact]
    public async Task A_refused_video_passes_with_its_code()
    {
        var stub = Services(_ => StubDownstream.Response(HttpStatusCode.UnprocessableEntity, """{"status":422,"code":"video_not_supported"}""", "application/problem+json"), _ => null);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().PostAsJsonAsync("/v1/media/videos", new { fileName = "film.mp4", contentType = "video/mp4", sizeBytes = 5 }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("video_not_supported");
    }

    [Fact]
    public async Task Publishing_a_version_whose_files_all_exist_publishes_it()
    {
        var stub = Services(_ => Lookup(), Materials);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/versions/{VersionId}/transitions", new { action = "publish" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Last.Uri.AbsolutePath.Should().Be($"/v1/editorial/versions/{VersionId}/transitions");
    }

    [Fact]
    public async Task Another_transition_does_not_ask_the_registry()
    {
        var stub = Services(_ => Lookup(Gone), Materials);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().PostAsJsonAsync($"/v1/materials/editorial/versions/{VersionId}/transitions", new { action = "submit" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        To(stub, "media.test").Should().BeEmpty();
    }

    [Fact]
    public async Task A_person_with_a_missing_photo_is_422_and_is_not_saved()
    {
        var stub = Services(_ => Lookup(Gone), _ => StubDownstream.Response(HttpStatusCode.OK, """{"code":"anna"}"""));
        await using var bff = new BffHost(stub);

        var response = await bff.Client().PutAsJsonAsync("/v1/materials/editorial/persons/anna/pl", new { name = "Anna", photoMediaCode = Gone }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString().Should().Be("missing_media");
        To(stub, "materials.test").Should().BeEmpty();
    }

    [Fact]
    public async Task Deleting_a_file_that_a_version_uses_is_409_and_the_file_stays()
    {
        var usage = $$"""{"items":[{"kind":"content","contentId":"{{VersionId}}","versionId":"{{VersionId}}","language":"pl","state":"draft","placement":"body"}]}""";
        var stub = Services(_ => StubDownstream.Response(HttpStatusCode.NoContent, ""), _ => StubDownstream.Response(HttpStatusCode.OK, usage));
        await using var bff = new BffHost(stub);

        var response = await bff.Client().DeleteAsync($"/v1/media/{Present}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        problem.GetProperty("code").GetString().Should().Be("media_in_use");
        problem.GetProperty("usages").GetArrayLength().Should().Be(1);
        stub.Requests.Single().Uri.PathAndQuery.Should().Be($"/v1/editorial/where-used?kind=media&code={Present}");
    }

    [Fact]
    public async Task Deleting_an_unused_file_deletes_it_in_the_registry()
    {
        var stub = Services(_ => StubDownstream.Response(HttpStatusCode.NoContent, ""), _ => StubDownstream.Response(HttpStatusCode.OK, """{"items":[]}"""));
        await using var bff = new BffHost(stub);

        var response = await bff.Client().DeleteAsync($"/v1/media/{Present}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        stub.Last.Method.Should().Be(HttpMethod.Delete);
        stub.Last.Uri.ToString().Should().Be($"http://media.test/v1/media/{Present}");
    }

    [Fact]
    public async Task An_upload_passes_the_file_and_its_type_to_the_registry_and_answers_201()
    {
        var stub = Services(_ =>
        {
            var created = StubDownstream.Response(HttpStatusCode.Created, $$"""{"code":"{{Present}}","kind":"image","contentType":"image/png","sizeBytes":3}""");
            created.Headers.Location = new Uri($"/v1/media/{Present}", UriKind.Relative);
            return created;
        }, _ => null);
        await using var bff = new BffHost(stub);
        var file = new ByteArrayContent("PNG"u8.ToArray());
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");

        var response = await bff.Client().PostAsync("/v1/media", new MultipartFormDataContent { { file, "file", "sen.png" } }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.ToString().Should().Be($"/v1/media/{Present}");
        stub.Last.Uri.ToString().Should().Be("http://media.test/v1/media");
        stub.Last.Body.Should().Contain("sen.png").And.Contain("Content-Type: image/png").And.Contain("PNG");
        stub.Last.Authorization.Should().StartWith("Bearer ");
    }

    [Fact]
    public async Task An_upload_the_registry_puts_off_says_when_to_come_back()
    {
        var stub = Services(_ =>
        {
            var later = StubDownstream.Response(HttpStatusCode.ServiceUnavailable, """{"code":"storage_unavailable"}""");
            later.Headers.TryAddWithoutValidation("Retry-After", "7");
            return later;
        }, _ => null);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().PostAsync("/v1/media", new MultipartFormDataContent { { new ByteArrayContent("PNG"u8.ToArray()), "file", "sen.png" } }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(7));
    }

    [Fact]
    public async Task The_list_of_one_content_and_the_unused_files_take_what_the_materials_service_knows()
    {
        var stub = Services(
            _ => StubDownstream.Response(HttpStatusCode.OK, """{"items":[]}"""),
            request => StubDownstream.Response(HttpStatusCode.OK, request.RequestUri!.Query.Length > 0 ? $$"""{"items":["{{Present}}"]}""" : $$"""{"items":["{{Present}}","{{Gone}}"]}"""));
        await using var bff = new BffHost(stub);

        var plain = await bff.Client().GetAsync("/v1/media?kind=image&q=okno&sort=name&sizeBytes=3&limit=5", Ct);
        To(stub, "materials.test").Should().BeEmpty();
        var plainBody = stub.Last.Body;
        await bff.Client().GetAsync($"/v1/media?view=unused&contentId={VersionId}", Ct);

        plain.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Last.Uri.ToString().Should().Be("http://media.test/v1/media/search");
        plainBody.Should().Contain("\"kind\":\"image\"").And.Contain("\"q\":\"okno\"").And.Contain("\"sort\":\"name\"").And.Contain("\"sizeBytes\":3").And.Contain("\"limit\":5");
        stub.Last.Body.Should().Contain($"\"codes\":[\"{Present}\"]").And.Contain($"\"usedCodes\":[\"{Present}\",\"{Gone}\"]");
    }

    [Fact]
    public async Task The_counts_know_which_files_are_used()
    {
        var stub = Services(
            _ => StubDownstream.Response(HttpStatusCode.OK, """{"all":2,"undescribed":1,"unused":1,"preparing":0,"expired":3,"bin":4}"""),
            _ => StubDownstream.Response(HttpStatusCode.OK, $$"""{"items":["{{Present}}"]}"""));
        await using var bff = new BffHost(stub);

        var counts = await bff.Client().GetStringAsync("/v1/media/counts?q=okno", Ct);

        counts.Should().Be("""{"all":2,"undescribed":1,"unused":1,"preparing":0,"expired":3,"bin":4}""");
        stub.Last.Uri.ToString().Should().Be("http://media.test/v1/media/counts");
        stub.Last.Body.Should().Contain($"\"usedCodes\":[\"{Present}\"]");
    }

    [Fact]
    public async Task A_file_is_renamed_and_replaced_in_the_registry()
    {
        var stub = Services(request => StubDownstream.Response(request.RequestUri!.AbsolutePath.EndsWith("/file", StringComparison.Ordinal) ? HttpStatusCode.OK : HttpStatusCode.NoContent, ""), _ => null);
        await using var bff = new BffHost(stub);

        var renamed = await bff.Client().PutAsJsonAsync($"/v1/media/{Present}/name", new { fileName = "Okno" }, Ct);
        var nameBody = stub.Last.Body;
        var replaced = await bff.Client().PutAsync($"/v1/media/{Present}/file", new MultipartFormDataContent { { new ByteArrayContent("JPEG"u8.ToArray()), "file", "okno.jpg" } }, Ct);

        renamed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        nameBody.Should().Contain("Okno");
        replaced.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Last.Method.Should().Be(HttpMethod.Put);
        stub.Last.Uri.ToString().Should().Be($"http://media.test/v1/media/{Present}/file");
        stub.Last.Body.Should().Contain("okno.jpg").And.Contain("JPEG");
    }

    [Theory]
    [InlineData("contentId")]
    [InlineData("courseId")]
    public async Task An_upload_passes_the_content_or_the_course_to_the_registry(string parameter)
    {
        var stub = Services(_ => StubDownstream.Response(HttpStatusCode.Created, "{}"), _ => null);
        await using var bff = new BffHost(stub);

        await bff.Client().PostAsync($"/v1/media?{parameter}={VersionId}&other=1", new MultipartFormDataContent { { new ByteArrayContent([1]), "file", "sen.png" } }, Ct);

        stub.Last.Uri.PathAndQuery.Should().Be($"/v1/media?{parameter}={VersionId}");
    }

    [Fact]
    public async Task Subtitles_go_to_the_registry_as_the_same_multipart_body()
    {
        var stub = Services(_ => StubDownstream.Response(HttpStatusCode.NoContent, ""), _ => null);
        await using var bff = new BffHost(stub);
        var file = new StringContent("WEBVTT");
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("text/vtt");

        var response = await bff.Client().PutAsync($"/v1/media/{Present}/texts/pl/subtitles", new MultipartFormDataContent { { file, "file", "pl.vtt" } }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        stub.Last.Method.Should().Be(HttpMethod.Put);
        stub.Last.Uri.ToString().Should().Be($"http://media.test/v1/media/{Present}/texts/pl/subtitles");
        stub.Last.Body.Should().Contain("name=file").And.Contain("Content-Type: text/vtt").And.Contain("WEBVTT");
    }

    [Fact]
    public async Task A_registry_lost_during_an_upload_is_503()
    {
        var stub = new StubDownstream((_, _) => throw new HttpRequestException("brak połączenia"));
        await using var bff = new BffHost(stub);

        var response = await bff.Client().PostAsync("/v1/media", new MultipartFormDataContent { { new ByteArrayContent([1]), "file", "a.png" } }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task An_unavailable_registry_is_503()
    {
        var stub = new StubDownstream((_, _) => throw new HttpRequestException("brak połączenia"));
        await using var bff = new BffHost(stub);

        var response = await bff.Client().GetAsync($"/v1/media/{Present}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
}
