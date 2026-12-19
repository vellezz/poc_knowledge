using System.Net;
using System.Text.Json;

namespace Bff.Tests.Reader;

public class MediaAddressTests
{
    private const string Id = "6f9619ff-8b86-d011-b42d-00cf4fc964ff";
    private const string Image = "1vBzKnY4HTEUe0WykeWiuJ";
    private const string Photo = "6S6bAaG6dtF922BhSz6cFQ";

    private const string Resolved =
        """{"items":[{"code":"1vBzKnY4HTEUe0WykeWiuJ","kind":"image","contentType":"image/png","sizeBytes":3,"url":"http://s3.test/a","expiresAt":"2026-12-07T12:00:00+00:00"}],"missing":["6S6bAaG6dtF922BhSz6cFQ"]}""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Content(params string[] mediaCodes) => JsonSerializer.Serialize(new
    {
        summary = new { id = Id, language = "en", title = "t" },
        body = new { type = "doc" },
        persons = new object[] { new { code = "anna", photoMediaCode = Photo }, new { code = "jan", photoMediaCode = Image }, new { code = "ewa" } },
        mediaCodes,
    });

    // The addresses of a DFS share, relative to the service; the one of S3 is whole.
    private const string ResolvedOnShare =
        """{"items":[{"code":"1vBzKnY4HTEUe0WykeWiuJ","kind":"audio","contentType":"audio/mpeg","sizeBytes":3,"url":"v1/media/content/materials/M/a.mp3?purpose=view&expires=9&signature=s","expiresAt":"2026-12-07T12:00:00+00:00","subtitlesUrl":"v1/media/content/materials/M/a.pl.vtt?purpose=view&expires=9&signature=t"}],"missing":[]}""";

    private static StubDownstream Services(string materials, HttpStatusCode materialsStatus = HttpStatusCode.OK, string resolved = Resolved)
        => new((request, _) => Task.FromResult(request.RequestUri!.Host == "media.test"
            ? StubDownstream.Response(HttpStatusCode.OK, resolved)
            : StubDownstream.Response(materialsStatus, materials,
                materialsStatus == HttpStatusCode.OK ? "application/json" : "application/problem+json")));

    private static IEnumerable<RecordedRequest> ToRegistry(StubDownstream stub) => stub.Requests.Where(r => r.Uri.Host == "media.test");

    private static JsonElement Body(RecordedRequest request) => JsonDocument.Parse(request.Body!).RootElement;

    [Fact]
    public async Task The_media_of_a_content_are_the_addresses_of_its_files_and_its_authors_photos_in_its_language()
    {
        var stub = Services(Content(Image));
        await using var bff = new BffHost(stub);

        var response = await bff.Client().GetAsync($"/v1/materials/contents/{Id}/media", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"url\":\"http://s3.test/a\"").And.Contain($"\"missing\":[\"{Photo}\"]");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        response.Headers.ETag.Should().BeNull();
        var resolve = Body(ToRegistry(stub).Single());
        resolve.GetProperty("codes").EnumerateArray().Select(c => c.GetString()).Should().Equal(Image, Photo);
        resolve.GetProperty("language").GetString().Should().Be("en");
        resolve.GetProperty("purpose").GetString().Should().Be("view");
        ToRegistry(stub).Single().Uri.AbsolutePath.Should().Be("/v1/media/resolve");
    }

    [Fact]
    public async Task The_media_of_a_course_are_the_addresses_of_its_files()
    {
        var course = JsonSerializer.Serialize(new { summary = new { id = Id, language = "pl" }, mediaCodes = new[] { Image } });
        var stub = Services(course);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().GetAsync($"/v1/materials/courses/{Id}/media", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Requests.First().Uri.AbsolutePath.Should().Be($"/v1/catalog/courses/{Id}");
        var resolve = Body(ToRegistry(stub).Single());
        resolve.GetProperty("codes").EnumerateArray().Select(c => c.GetString()).Should().Equal(Image);
        resolve.GetProperty("language").GetString().Should().Be("pl");
    }

    [Fact]
    public async Task A_content_without_files_answers_an_empty_list_without_asking_the_registry()
    {
        var stub = Services(JsonSerializer.Serialize(new { summary = new { id = Id, language = "pl" }, mediaCodes = Array.Empty<string>() }));
        await using var bff = new BffHost(stub);

        var response = await bff.Client().GetAsync($"/v1/materials/contents/{Id}/media", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        body.GetProperty("items").GetArrayLength().Should().Be(0);
        body.GetProperty("missing").GetArrayLength().Should().Be(0);
        ToRegistry(stub).Should().BeEmpty();
    }

    [Fact]
    public async Task A_content_the_reader_cannot_see_is_404_without_asking_the_registry()
    {
        var stub = Services("""{"status":404,"code":"not_found"}""", HttpStatusCode.NotFound);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().GetAsync($"/v1/materials/contents/{Id}/media", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ToRegistry(stub).Should().BeEmpty();
    }

    [Fact]
    public async Task The_offline_package_carries_download_addresses_of_all_its_files()
    {
        var package = $$"""{"content":{{Content(Image)}},"mediaCodes":["{{Image}}"],"sizeBytes":10}""";
        var stub = Services(package);
        await using var bff = new BffHost(stub);

        var response = await bff.Client().GetAsync($"/v1/materials/contents/{Id}/offline", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        body.GetProperty("sizeBytes").GetInt64().Should().Be(10);
        body.GetProperty("content").GetProperty("summary").GetProperty("language").GetString().Should().Be("en");
        body.GetProperty("media").GetProperty("items")[0].GetProperty("url").GetString().Should().Be("http://s3.test/a");
        var resolve = Body(ToRegistry(stub).Single());
        resolve.GetProperty("purpose").GetString().Should().Be("download");
        resolve.GetProperty("codes").EnumerateArray().Select(c => c.GetString()).Should().Equal(Image, Photo);
    }

    [Theory]
    [InlineData("https://mental.test", "https://mental.test/")]
    [InlineData("https://mental.test/api/", "https://mental.test/api/")]
    [InlineData("", "http://localhost/")] // the host of the request
    public async Task A_relative_address_becomes_an_address_of_this_bff(string publicBaseUrl, string expected)
    {
        await using var bff = new BffHost(Services(Content(Image), resolved: ResolvedOnShare), ("PublicBaseUrl", publicBaseUrl));

        var item = await FirstItemAsync(bff, $"/v1/materials/contents/{Id}/media", body => body);

        item.GetProperty("url").GetString().Should().Be(expected + "v1/media/content/materials/M/a.mp3?purpose=view&expires=9&signature=s");
        item.GetProperty("subtitlesUrl").GetString().Should().Be(expected + "v1/media/content/materials/M/a.pl.vtt?purpose=view&expires=9&signature=t");
    }

    [Fact]
    public async Task An_absolute_address_is_not_changed()
    {
        await using var bff = new BffHost(Services(Content(Image)), ("PublicBaseUrl", "https://mental.test"));

        var item = await FirstItemAsync(bff, $"/v1/materials/contents/{Id}/media", body => body);

        item.GetProperty("url").GetString().Should().Be("http://s3.test/a");
        item.TryGetProperty("subtitlesUrl", out _).Should().BeFalse();
    }

    [Fact]
    public async Task The_offline_package_has_absolute_addresses_too()
    {
        var package = $$"""{"content":{{Content(Image)}},"mediaCodes":["{{Image}}"],"sizeBytes":10}""";
        await using var bff = new BffHost(Services(package, resolved: ResolvedOnShare), ("PublicBaseUrl", "https://mental.test"));

        var item = await FirstItemAsync(bff, $"/v1/materials/contents/{Id}/offline", body => body.GetProperty("media"));

        item.GetProperty("url").GetString().Should().StartWith("https://mental.test/v1/media/content/");
    }

    [Fact]
    public async Task A_public_address_that_is_not_http_stops_the_start()
    {
        await using var bff = new BffHost(Services(Content(Image)), ("PublicBaseUrl", "mental.test"));

        bff.Invoking(b => b.CreateClient()).Should().Throw<Exception>().WithMessage("*PublicBaseUrl*");
    }

    private static async Task<JsonElement> FirstItemAsync(BffHost bff, string path, Func<JsonElement, JsonElement> resolved)
    {
        var body = JsonDocument.Parse(await bff.Client().GetStringAsync(path, Ct)).RootElement;
        return resolved(body).GetProperty("items")[0];
    }
}
