using System.Net;
using System.Net.Http.Headers;
using Media.Application.Ports;
using Media.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Media.IntegrationTests.Http;

/// <summary>The files of a DFS share, served by the service itself; no token and no database take part.</summary>
public sealed class MediaContentTests : IDisposable
{
    private const string Key = "materials/M/sen-C.png";

    private static readonly byte[] Content = [.. Enumerable.Range(0, 100).Select(i => (byte)i)];

    private readonly string _root = Directory.CreateTempSubdirectory("media-dfs-").FullName;
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _http;

    public MediaContentTests()
    {
        _app = Host(("Storage:Provider", "Dfs"), ("Storage:Dfs:RootPath", _root), ("Storage:Dfs:UrlSigningKey", new string('k', 32)));
        _http = _app.CreateClient();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _http.Dispose();
        _app.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [InlineData("materials/M/sen-C.png", "image/png")]
    [InlineData("materials/M/sen-C.mp3", "audio/mpeg")]
    [InlineData("materials/M/sen-C.ogg", "audio/ogg")]
    [InlineData("materials/M/sen-C.pl.vtt", "text/vtt")]
    [InlineData("materials/M/sen-C.bez-typu", "application/octet-stream")]
    public async Task A_signed_address_gives_the_whole_file_with_its_type(string key, string type)
    {
        using var response = await _http.GetAsync(await AddressAsync(key), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be(type);
        response.Headers.AcceptRanges.Should().Equal("bytes");
        response.Headers.CacheControl!.Private.Should().BeTrue();
        response.Headers.CacheControl.MaxAge!.Value.Should().BeCloseTo(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(30));
        response.Content.Headers.ContentDisposition.Should().BeNull();
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().Equal(Content);
    }

    [Fact]
    public async Task A_range_gives_206_with_the_asked_bytes()
    {
        using var response = await SendAsync(HttpMethod.Get, await AddressAsync(Key), new RangeHeaderValue(10, 19));

        response.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        response.Content.Headers.ContentRange!.ToString().Should().Be("bytes 10-19/100");
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().Equal(Content[10..20]);
    }

    [Fact]
    public async Task A_range_past_the_end_is_416()
    {
        using var response = await SendAsync(HttpMethod.Get, await AddressAsync(Key), new RangeHeaderValue(100, null));

        response.StatusCode.Should().Be(HttpStatusCode.RequestedRangeNotSatisfiable);
    }

    [Fact]
    public async Task Head_gives_the_length_without_a_body()
    {
        using var response = await SendAsync(HttpMethod.Head, await AddressAsync(Key));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentLength.Should().Be(100);
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("sen-C.png", "inny-D.png")]
    [InlineData("purpose=view", "purpose=download")]
    [InlineData("purpose=view", "purpose=View")]
    [InlineData("expires=", "expires=9")]
    [InlineData("signature=", "signature=A")]
    [InlineData("signature=", "other=")]
    public async Task A_changed_key_purpose_expiry_or_signature_is_403(string from, string to)
    {
        await AddressAsync("materials/M/inny-D.png");
        var address = (await AddressAsync(Key)).OriginalString.Replace(from, to, StringComparison.Ordinal);

        using var response = await _http.GetAsync(address, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_expired_address_is_403()
    {
        var address = await AddressAsync(Key, validFor: TimeSpan.FromSeconds(1));
        await Task.Delay(TimeSpan.FromSeconds(2.5), Ct);

        using var response = await _http.GetAsync(address, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_deleted_file_is_404()
    {
        var address = await AddressAsync(Key);
        await _app.Services.GetRequiredService<IMediaStorage>().DeleteAsync(Key, Ct);

        using var response = await _http.GetAsync(address, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_download_address_is_an_attachment()
    {
        using var response = await _http.GetAsync(await AddressAsync(Key, UrlPurpose.Download), Ct);

        response.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        response.Content.Headers.ContentDisposition.FileName.Should().Be("sen-C.png");
    }

    [Fact]
    public async Task An_svg_cannot_run_scripts()
    {
        using var response = await _http.GetAsync(await AddressAsync("materials/M/rysunek-C.svg"), Ct);

        response.Content.Headers.ContentType!.MediaType.Should().Be("image/svg+xml");
        response.Headers.GetValues("Content-Security-Policy").Should().Equal("sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data:");
        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
    }

    [Fact]
    public async Task With_another_storage_the_route_is_404()
    {
        var address = await AddressAsync(Key);
        await using var s3 = Host(("Storage:S3:AccessKey", "dev"), ("Storage:S3:SecretKey", "dev"));
        using var http = s3.CreateClient();

        using var response = await http.GetAsync(address, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static WebApplicationFactory<Program> Host(params (string Key, string Value)[] settings)
        => new TestHost<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Media", "Server=nie-uzywany;Database=media");
            builder.UseSetting("Auth:Authority", TestIdentity.Issuer);
            builder.UseSetting("Auth:Audiences:0", TestIdentity.Audience);
            builder.UseSetting("Auth:SigningKey", TestIdentity.SigningKey);
            foreach (var (key, value) in settings) builder.UseSetting(key, value);
        });

    private async Task<Uri> AddressAsync(string key, UrlPurpose purpose = UrlPurpose.View, TimeSpan? validFor = null)
    {
        var storage = _app.Services.GetRequiredService<IMediaStorage>();
        await storage.UploadAsync(key, new MemoryStream(Content), "ignored", Ct);
        return await storage.GetTemporaryUrlAsync(key, validFor ?? TimeSpan.FromMinutes(5), purpose, Ct);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, Uri address, RangeHeaderValue? range = null)
    {
        using var request = new HttpRequestMessage(method, address) { Headers = { Range = range } };
        return await _http.SendAsync(request, Ct);
    }
}
