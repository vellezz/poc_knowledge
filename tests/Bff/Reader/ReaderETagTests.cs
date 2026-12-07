using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace Bff.Tests.Reader;

public class ReaderETagTests
{
    private const string Detail = """{"summary":{"title":"Sen"},"bodySchemaVersion":1,"body":{"blocks":[{"type":"p","text":"x"}]},"persons":[],"sources":[],"followUps":[],"terms":[],"completion":{},"mediaCodes":[]}""";

    private const string Path = "/v1/materials/contents/6f9619ff-8b86-d011-b42d-00cf4fc964ff";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Path)]
    [InlineData("/v1/materials/courses/6f9619ff-8b86-d011-b42d-00cf4fc964ff")]
    public async Task A_detail_has_a_strong_etag_of_its_body_and_cache_headers(string path)
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, Detail));

        var response = await bff.Client().GetAsync(path, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsByteArrayAsync(Ct);
        response.Headers.ETag!.IsWeak.Should().BeFalse();
        response.Headers.ETag.Tag.Should().Be($"\"{Convert.ToHexStringLower(SHA256.HashData(body))[..32]}\"");
        response.Headers.CacheControl.Should().BeEquivalentTo(new CacheControlHeaderValue { Private = true, NoCache = true });
        response.Headers.Vary.Should().Equal("Accept-Language", "Authorization");
    }

    [Theory]
    [InlineData("{0}")]
    [InlineData("W/{0}")]
    [InlineData("\"other\", {0}")]
    [InlineData("*")]
    public async Task A_matching_if_none_match_is_304_without_body(string ifNoneMatch)
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, Detail));
        var client = bff.Client();
        var etag = (await client.GetAsync(Path, Ct)).Headers.ETag!.Tag;

        using var request = new HttpRequestMessage(HttpMethod.Get, Path);
        request.Headers.TryAddWithoutValidation("If-None-Match", string.Format(System.Globalization.CultureInfo.InvariantCulture, ifNoneMatch, etag));
        var response = await client.SendAsync(request, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().BeEmpty();
        response.Headers.ETag!.Tag.Should().Be(etag);
        response.Headers.CacheControl.Should().BeEquivalentTo(new CacheControlHeaderValue { Private = true, NoCache = true });
    }

    [Fact]
    public async Task Another_etag_gets_the_full_body()
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, Detail));
        var client = bff.Client();
        client.DefaultRequestHeaders.IfNoneMatch.Add(new EntityTagHeaderValue("\"0123456789abcdef0123456789abcdef\""));

        var response = await client.GetAsync(Path, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Ct)).Should().Contain("\"blocks\"");
    }

    [Fact]
    public async Task Lists_have_no_etag()
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, """{"items":[]}"""));

        var response = await bff.Client().GetAsync("/v1/materials/contents", Ct);

        response.Headers.ETag.Should().BeNull();
    }
}
