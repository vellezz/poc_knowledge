using System.Net;
using System.Net.Http.Headers;
using Materials.Application.Storage;
using Materials.Infrastructure.Storage;

namespace Materials.IntegrationTests.Storage;

public sealed class S3MediaStorageTests(SeaweedFsFixture fixture) : IClassFixture<SeaweedFsFixture>, IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly S3MediaStorage _storage = fixture.CreateStorage();
    private readonly HttpClient _http = new();

    public void Dispose()
    {
        _http.Dispose();
        _storage.Dispose();
    }

    [Fact]
    public async Task An_uploaded_file_can_be_downloaded_from_the_signed_url_with_the_same_content()
    {
        var content = Bytes(2048);
        var url = await UploadAsync("media/read.bin", content);

        var response = await _http.GetAsync(url, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().Equal(content);
    }

    [Fact]
    public async Task The_signed_url_is_read_only()
    {
        var url = await UploadAsync("media/readonly.bin", Bytes(16));

        var response = await _http.PutAsync(url, new ByteArrayContent(Bytes(16)), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_signed_url_stops_working_after_it_expires()
    {
        await _storage.UploadAsync("media/expiring.bin", new MemoryStream(Bytes(16)), "application/octet-stream", Ct);
        var url = await _storage.GetTemporaryUrlAsync("media/expiring.bin", TimeSpan.FromSeconds(2), UrlPurpose.Stream, Ct);
        (await _http.GetAsync(url, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        await Task.Delay(TimeSpan.FromSeconds(4), Ct);

        (await _http.GetAsync(url, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_url_without_a_signature_is_forbidden()
    {
        var url = await UploadAsync("media/unsigned.bin", Bytes(16));
        var unsigned = new UriBuilder(url) { Query = string.Empty }.Uri;

        (await _http.GetAsync(unsigned, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_download_url_returns_content_disposition_attachment()
    {
        await _storage.UploadAsync("media/download.bin", new MemoryStream(Bytes(16)), "application/octet-stream", Ct);
        var url = await _storage.GetTemporaryUrlAsync("media/download.bin", TimeSpan.FromMinutes(5), UrlPurpose.Download, Ct);

        var response = await _http.GetAsync(url, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition.Should().NotBeNull();
        response.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
    }

    [Fact]
    public async Task A_stream_url_has_no_attachment_disposition()
    {
        var url = await UploadAsync("media/stream.bin", Bytes(16));

        var response = await _http.GetAsync(url, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition?.DispositionType.Should().NotBe("attachment");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(8 * 24 * 3600)]
    public async Task A_validity_outside_zero_to_seven_days_is_rejected(int seconds)
        => await _storage.Invoking(s => s.GetTemporaryUrlAsync("media/any.bin", TimeSpan.FromSeconds(seconds), UrlPurpose.Stream, Ct))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();

    [Fact]
    public async Task A_range_request_returns_206_and_the_requested_bytes()
    {
        var content = Bytes(100);
        var url = await UploadAsync("media/range.bin", content);
        using var request = new HttpRequestMessage(HttpMethod.Get, url) { Headers = { Range = new RangeHeaderValue(0, 9) } };

        var response = await _http.SendAsync(request, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().Equal(content[..10]);
    }

    [Fact]
    public async Task Deleting_a_missing_key_does_not_throw()
        => await _storage.Invoking(s => s.DeleteAsync("media/never-uploaded.bin", Ct)).Should().NotThrowAsync();

    [Fact]
    public async Task The_url_is_computed_for_the_public_endpoint_not_the_internal_address()
    {
        var url = await UploadAsync("media/public.bin", Bytes(16));

        var publicEndpoint = new Uri(fixture.Options.PublicEndpoint!);
        url.GetLeftPart(UriPartial.Authority).Should().Be(publicEndpoint.GetLeftPart(UriPartial.Authority));
        (await _http.GetAsync(url, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<Uri> UploadAsync(string key, byte[] content)
    {
        await _storage.UploadAsync(key, new MemoryStream(content), "application/octet-stream", Ct);
        return await _storage.GetTemporaryUrlAsync(key, TimeSpan.FromMinutes(5), UrlPurpose.Stream, Ct);
    }

    private static byte[] Bytes(int length) => [.. Enumerable.Range(0, length).Select(i => (byte)(i % 251))];
}
