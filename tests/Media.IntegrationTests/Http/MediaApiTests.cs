using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Media.Application;
using Media.Application.Ports;
using Media.Domain;
using Media.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Media.IntegrationTests.Http;

[Collection(MediaAppCollection.Name)]
public sealed class MediaApiTests(MediaAppFixture app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Editor = [MediaScopes.Read, MediaScopes.Write, MediaScopes.Delete];

    private static MultipartFormDataContent Form(byte[] bytes, string contentType, string fileName = "plik.bin")
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private async Task<string> UploadAsync(byte[] bytes, string contentType)
    {
        using var client = app.Client(Editor);
        using var response = await client.PostAsync("/v1/media", Form(bytes, contentType), Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString()!;
    }

    private async Task<JsonElement> ResolveAsync(string code, string purpose = "view", string language = "pl")
    {
        using var client = app.Client(MediaScopes.Access);
        using var response = await client.PostAsJsonAsync("/v1/media/resolve", new { codes = new[] { code }, language, purpose }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<JsonElement> SearchAsync(HttpClient client, object search)
    {
        using var response = await client.PostAsJsonAsync("/v1/media/search", search, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    [Fact]
    public async Task The_counts_are_those_of_what_is_looked_for()
    {
        using var client = app.Client(Editor);
        var upload = await client.PostAsync("/v1/media", Form("PNG"u8.ToArray(), "image/png", "licznik-kw4.png"), Ct);
        var code = (await upload.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString();

        using var response = await client.PostAsJsonAsync("/v1/media/counts", new { q = "licznik kw4", usedCodes = new[] { code, "zły kod" } }, Ct);

        (await response.Content.ReadAsStringAsync(Ct)).Should().Be("{\"all\":1,\"undescribed\":1,\"unused\":0,\"preparing\":0,\"expired\":0,\"bin\":0}");
    }

    [Fact]
    public async Task A_file_gets_labels_rights_and_a_focal_point_and_comes_back_from_the_bin_and_from_an_earlier_version()
    {
        var code = await UploadAsync("PNG"u8.ToArray(), "image/png");
        using var client = app.Client(Editor);
        async Task<JsonElement> DetailAsync() => await client.GetFromJsonAsync<JsonElement>($"/v1/media/{code}", Ct);

        (await client.PostAsJsonAsync("/v1/media/labels", new { codes = new[] { code }, add = new[] { "Sen zk4", "plecy zk4" } }, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PostAsJsonAsync("/v1/media/labels", new { codes = new[] { code }, remove = new[] { "plecy zk4" } }, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"/v1/media/{code}/rights", new { author = "Jan Kowalski", license = "CC BY 4.0", rightsExpireOn = "2020-01-31" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"/v1/media/{code}/focal-point", new { x = 0.25, y = 2 }, Ct)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await client.PutAsJsonAsync($"/v1/media/{code}/focal-point", new { x = 0.25, y = 0.5 }, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ResolveAsync(code)).GetProperty("items")[0].GetProperty("focalPoint").GetProperty("y").GetDouble().Should().Be(0.5);
        using var replaced = await client.PutAsync($"/v1/media/{code}/file", Form("JPEG!"u8.ToArray(), "image/jpeg", "nowe.jpg"), Ct);
        replaced.StatusCode.Should().Be(HttpStatusCode.OK, await replaced.Content.ReadAsStringAsync(Ct));

        var detail = await DetailAsync();
        detail.GetProperty("labels").EnumerateArray().Select(l => l.GetString()).Should().Equal("sen zk4");
        detail.GetProperty("author").GetString().Should().Be("Jan Kowalski");
        detail.GetProperty("rightsExpireOn").GetString().Should().Be("2020-01-31");
        detail.GetProperty("focalPoint").ValueKind.Should().Be(JsonValueKind.Null, "to już inne zdjęcie");
        var version = detail.GetProperty("versions")[0];
        version.GetProperty("contentType").GetString().Should().Be("image/png");
        (await client.GetFromJsonAsync<JsonElement>("/v1/media/labels", Ct)).EnumerateArray().Select(l => l.GetProperty("name").GetString()).Should().Contain("sen zk4");
        (await SearchAsync(client, new { label = "SEN zk4", view = "expired" })).GetProperty("items")[0].GetProperty("code").GetString().Should().Be(code);

        using var restored = await client.PostAsync($"/v1/media/{code}/versions/{version.GetProperty("id").GetString()}/restore", null, Ct);
        restored.StatusCode.Should().Be(HttpStatusCode.OK, await restored.Content.ReadAsStringAsync(Ct));
        using var storage = new HttpClient();
        (await storage.GetStringAsync((await ResolveAsync(code)).GetProperty("items")[0].GetProperty("url").GetString(), Ct)).Should().Be("PNG");
        (await DetailAsync()).GetProperty("versions")[0].GetProperty("contentType").GetString().Should().Be("image/jpeg");

        (await client.DeleteAsync($"/v1/media/{code}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync($"/v1/media/{code}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsync($"/v1/media/bin/{code}/restore", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await DetailAsync()).GetProperty("code").GetString().Should().Be(code);
    }

    [Fact]
    public async Task A_file_is_renamed_and_replaced_under_the_same_code()
    {
        var code = await UploadAsync("PNG"u8.ToArray(), "image/png");
        using var client = app.Client(Editor);

        (await client.PutAsJsonAsync($"/v1/media/{code}/name", new { fileName = "Okno" }, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var replaced = await client.PutAsync($"/v1/media/{code}/file", Form("JPEG"u8.ToArray(), "image/jpeg", "nowe.jpg"), Ct);

        replaced.StatusCode.Should().Be(HttpStatusCode.OK, await replaced.Content.ReadAsStringAsync(Ct));
        var detail = await client.GetFromJsonAsync<JsonElement>($"/v1/media/{code}", Ct);
        detail.GetProperty("originalFileName").GetString().Should().Be("Okno.jpg");
        var url = (await ResolveAsync(code)).GetProperty("items")[0].GetProperty("url").GetString()!;
        using var storage = new HttpClient();
        (await storage.GetStringAsync(url, Ct)).Should().Be("JPEG");
        using var other = await client.PutAsync($"/v1/media/{code}/file", Form("PDF"u8.ToArray(), "application/pdf"), Ct);
        other.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task The_list_finds_files_by_a_part_of_their_name()
    {
        using var client = app.Client(Editor);
        (await client.PostAsync("/v1/media", Form("PNG"u8.ToArray(), "image/png", "Oddech 100%-xq7.png"), Ct)).StatusCode.Should().Be(HttpStatusCode.Created);

        var found = await SearchAsync(client, new { q = "oddech 100%-XQ7" });
        var none = await SearchAsync(client, new { kind = "audio", q = "xq7" });

        found.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("originalFileName").GetString()).Should().Equal("Oddech 100%-xq7.png");
        none.GetProperty("items").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task The_list_names_the_languages_an_image_is_described_in()
    {
        using var client = app.Client(Editor);
        var upload = await client.PostAsync("/v1/media", Form("PNG"u8.ToArray(), "image/png", "opis-zz3.png"), Ct);
        var code = (await upload.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString();
        async Task<JsonElement> Languages() => (await SearchAsync(client, new { q = "opis-zz3" })).GetProperty("items")[0].GetProperty("altLanguages");
        (await Languages()).GetArrayLength().Should().Be(0);

        (await client.PutAsJsonAsync($"/v1/media/{code}/texts/pl", new { alt = "Okno" }, Ct)).EnsureSuccessStatusCode();

        (await Languages()).EnumerateArray().Select(l => l.GetString()).Should().Equal("pl");
    }

    [Fact]
    public async Task An_upload_answers_201_with_the_location_and_the_code()
    {
        using var client = app.Client(Editor);

        using var response = await client.PostAsync("/v1/media", Form("PNG"u8.ToArray(), "image/png", "sen.png"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var code = body.GetProperty("code").GetString()!;
        code.Should().HaveLength(22);
        body.GetProperty("kind").GetString().Should().Be("image");
        body.GetProperty("sizeBytes").GetInt64().Should().Be(3);
        response.Headers.Location!.ToString().Should().Be($"/v1/media/{code}");

        var detail = await client.GetFromJsonAsync<JsonElement>($"/v1/media/{code}", Ct);
        detail.GetProperty("originalFileName").GetString().Should().Be("sen.png");
        detail.GetProperty("createdBy").GetString().Should().Be("redaktor-1");
    }

    [Fact]
    public async Task An_upload_for_a_content_is_stored_in_the_folder_of_the_content()
    {
        var content = Guid.NewGuid();
        using var client = app.Client(Editor);

        using var response = await client.PostAsync($"/v1/media?contentId={content}", Form("PNG"u8.ToArray(), "image/png", "Sen głęboki.png"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var code = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString()!;
        (await ResolveAsync(code)).GetProperty("items")[0].GetProperty("url").GetString()
            .Should().Contain($"/materials/{content}/sen-gleboki-{code}.png?");
    }

    [Fact]
    public async Task An_upload_with_a_content_and_a_course_is_422()
    {
        using var client = app.Client(Editor);

        using var response = await client.PostAsync(
            $"/v1/media?contentId={Guid.NewGuid()}&courseId={Guid.NewGuid()}", Form("PNG"u8.ToArray(), "image/png"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"field\":\"courseId\"");
    }

    [Fact]
    public async Task Without_vimeo_a_video_is_422_video_not_supported()
    {
        using var client = app.Client(Editor);

        using var response = await client.PostAsJsonAsync("/v1/media/videos", Video, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"video_not_supported\"");
    }

    [Fact]
    public async Task A_video_is_registered_played_and_deleted()
    {
        var vimeo = new StubVimeo();
        await using var factory = app.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<IVideoPlatform>(vimeo)));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestIdentity.Token([.. Editor, MediaScopes.Access]));
        var content = Guid.NewGuid();

        using var created = await client.PostAsJsonAsync($"/v1/media/videos?contentId={content}", Video, Ct);

        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));
        var body = await created.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var code = body.GetProperty("code").GetString()!;
        body.GetProperty("uploadUrl").GetString().Should().Be("https://tus.test/v1");
        created.Headers.Location!.ToString().Should().Be($"/v1/media/{code}");
        (await client.GetFromJsonAsync<JsonElement>($"/v1/media/{code}", Ct)).GetProperty("status").GetString().Should().Be("uploading");
        using var resolved = await client.PostAsJsonAsync("/v1/media/resolve", new { codes = new[] { code }, language = "pl", purpose = "view" }, Ct);
        (await resolved.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("missing")[0].GetString().Should().Be(code);

        (await client.DeleteAsync($"/v1/media/{code}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        vimeo.Deleted.Should().BeEmpty();
        (await client.DeleteAsync($"/v1/media/bin/{code}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        vimeo.Deleted.Should().Equal("v1");
    }

    private static readonly object Video = new { fileName = "film.mp4", contentType = "video/mp4", sizeBytes = 5_000_000_000 };

    private sealed class StubVimeo : IVideoPlatform
    {
        public List<string> Deleted { get; } = [];

        public bool Enabled => true;

        public Task<VideoUpload> CreateAsync(MediaCode code, string title, long sizeBytes, CancellationToken ct) => Task.FromResult(new VideoUpload("v1", new Uri("https://tus.test/v1")));

        public Task UploadAsync(Uri uploadUrl, Stream content, long sizeBytes, CancellationToken ct) => throw new NotSupportedException();

        public Task<VideoStatus> GetStatusAsync(string videoId, CancellationToken ct) => throw new NotSupportedException();

        public Task<VideoLink?> GetLinkAsync(string videoId, VideoLinkKind kind, CancellationToken ct) => throw new NotSupportedException();

        public Task DeleteAsync(string videoId, CancellationToken ct)
        {
            Deleted.Add(videoId);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task A_refused_type_is_422_with_its_code()
    {
        using var client = app.Client(Editor);

        using var response = await client.PostAsync("/v1/media", Form("<html/>"u8.ToArray(), "text/html"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"unsupported_media_type\"");
    }

    [Fact]
    public async Task An_image_over_its_limit_is_413_with_its_code()
    {
        using var client = app.Client(Editor);

        using var response = await client.PostAsync("/v1/media", Form(new byte[20 * 1024 * 1024 + 1], "image/png"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"code\":\"media_too_large\"");
    }

    [Fact]
    public async Task Without_a_token_or_without_the_scope_the_request_is_refused()
    {
        using var anonymous = app.Client();
        using var reader = app.Client(MediaScopes.Access);

        (await anonymous.PostAsJsonAsync("/v1/media/search", new { }, Ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await reader.PostAsync("/v1/media", Form("x"u8.ToArray(), "image/png"), Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await reader.PostAsJsonAsync("/v1/media/search", new { }, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var editor = app.Client(Editor);
        (await editor.PostAsJsonAsync("/v1/media/resolve", new { codes = Array.Empty<string>(), language = "pl", purpose = "view" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // The bin is not for readers: their scope alone gets no address of a file taken away from them.
        object InBin(bool withBin) => new { codes = Array.Empty<string>(), language = "pl", purpose = "view", withBin };
        (await reader.PostAsJsonAsync("/v1/media/resolve", InBin(false), Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reader.PostAsJsonAsync("/v1/media/resolve", InBin(true), Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var panel = app.Client(MediaScopes.Access, MediaScopes.Read);
        (await panel.PostAsJsonAsync("/v1/media/resolve", InBin(true), Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_resolved_address_downloads_the_same_bytes_from_the_storage()
    {
        var bytes = Encoding.UTF8.GetBytes("dźwięk audio");
        var code = await UploadAsync(bytes, "audio/mpeg");

        var item = (await ResolveAsync(code)).GetProperty("items")[0];

        using var storage = new HttpClient();
        using var file = await storage.GetAsync(item.GetProperty("url").GetString(), Ct);
        file.StatusCode.Should().Be(HttpStatusCode.OK);
        (await file.Content.ReadAsByteArrayAsync(Ct)).Should().Equal(bytes);
        item.GetProperty("kind").GetString().Should().Be("audio");
        item.GetProperty("expiresAt").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow.AddHours(4), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task A_file_larger_than_one_upload_part_streams_to_the_storage_whole()
    {
        var bytes = new byte[19 * 1024 * 1024];
        Random.Shared.NextBytes(bytes);
        var code = await UploadAsync(bytes, "audio/mpeg");

        var item = (await ResolveAsync(code)).GetProperty("items")[0];

        item.GetProperty("sizeBytes").GetInt64().Should().Be(bytes.Length);
        using var storage = new HttpClient();
        (await storage.GetByteArrayAsync(item.GetProperty("url").GetString(), Ct)).Should().Equal(bytes);
    }

    [Fact]
    public async Task A_body_without_a_file_part_is_422()
    {
        using var client = app.Client(Editor);
        using var form = new MultipartFormDataContent { { new StringContent("x"), "other" } };

        using var response = await client.PostAsync("/v1/media", form, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task A_download_address_asks_for_an_attachment()
    {
        var code = await UploadAsync("%PDF"u8.ToArray(), "application/pdf");

        var url = (await ResolveAsync(code, "download")).GetProperty("items")[0].GetProperty("url").GetString();

        using var storage = new HttpClient();
        using var file = await storage.GetAsync(url, Ct);
        file.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
    }

    [Fact]
    public async Task Texts_and_subtitles_come_with_the_address_in_the_language_asked()
    {
        var code = await UploadAsync("audio"u8.ToArray(), "audio/mpeg");
        using var client = app.Client(Editor);
        (await client.PutAsJsonAsync($"/v1/media/{code}/texts/pl", new { caption = "Oddech", transcript = "Wdech, wydech." }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var vtt = Form(Encoding.UTF8.GetBytes("WEBVTT\n\n00:00.000 --> 00:01.000\nWdech"), "text/vtt", "pl.vtt");
        using var subtitles = await client.PutAsync($"/v1/media/{code}/texts/pl/subtitles", vtt, Ct);
        subtitles.StatusCode.Should().Be(HttpStatusCode.NoContent, await subtitles.Content.ReadAsStringAsync(Ct));

        var item = (await ResolveAsync(code)).GetProperty("items")[0];

        item.GetProperty("caption").GetString().Should().Be("Oddech");
        item.GetProperty("transcript").GetString().Should().Be("Wdech, wydech.");
        using var storage = new HttpClient();
        (await storage.GetStringAsync(item.GetProperty("subtitlesUrl").GetString(), Ct)).Should().StartWith("WEBVTT");
    }

    [Fact]
    public async Task A_file_in_the_bin_is_missing_for_readers_and_its_address_stops_working_when_it_is_removed_for_good()
    {
        var code = await UploadAsync("PNG"u8.ToArray(), "image/png");
        var url = (await ResolveAsync(code)).GetProperty("items")[0].GetProperty("url").GetString();
        using var client = app.Client(Editor);

        (await client.DeleteAsync($"/v1/media/{code}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var resolved = await ResolveAsync(code);
        using var panel = app.Client(MediaScopes.Access, MediaScopes.Read);
        using var inBin = await panel.PostAsJsonAsync("/v1/media/resolve", new { codes = new[] { code }, language = "pl", purpose = "view", withBin = true }, Ct);
        (await inBin.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("items").GetArrayLength().Should().Be(1);
        (await SearchAsync(client, new { view = "bin", codes = new[] { code } })).GetProperty("items")[0].GetProperty("deletedBy").GetString().Should().NotBeNullOrEmpty();
        (await client.DeleteAsync($"/v1/media/bin/{code}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var storage = new HttpClient();
        (await storage.GetAsync(url, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        resolved.GetProperty("items").GetArrayLength().Should().Be(0);
        resolved.GetProperty("missing")[0].GetString().Should().Be(code);
        (await client.GetAsync($"/v1/media/{code}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Lookup_tells_found_from_missing()
    {
        var code = await UploadAsync("PNG"u8.ToArray(), "image/png");
        using var client = app.Client(Editor);

        using var response = await client.PostAsJsonAsync("/v1/media/lookup", new { codes = new[] { code, "zly-kod" } }, Ct);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        body.GetProperty("found")[0].GetProperty("code").GetString().Should().Be(code);
        body.GetProperty("missing")[0].GetString().Should().Be("zly-kod");
    }

    [Fact]
    public async Task The_service_is_ready_with_its_database_and_storage()
    {
        using var client = app.Client();

        (await client.GetAsync("/healthz", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
