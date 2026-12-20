using System.Net;
using System.Net.Http.Headers;
using Media.Application.Ports;

namespace Media.IntegrationTests.Storage;

/// <summary>What every storage with addresses of its own does the same way (S3, Azure Blob).</summary>
public abstract class MediaStorageContract : IDisposable
{
    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    // The stores refuse an address differently: S3 with 403, Azure also with 401 or 404.
    private static readonly HttpStatusCode[] Refusals = [HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden, HttpStatusCode.NotFound];

    protected HttpClient Http { get; } = new();

    protected abstract IMediaStorage Storage { get; }

    protected abstract string PublicEndpoint { get; }

    public virtual void Dispose()
    {
        Http.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task An_uploaded_file_can_be_downloaded_from_the_signed_url_with_the_same_content_and_type()
    {
        var content = Bytes(2048);
        var url = await UploadAsync("media/read.bin", content, "image/png");

        var response = await Http.GetAsync(url, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().Equal(content);
    }

    [Fact]
    public async Task A_second_upload_replaces_the_object()
    {
        await UploadAsync("media/replaced.bin", Bytes(100));
        var url = await UploadAsync("media/replaced.bin", Bytes(7));

        (await Http.GetByteArrayAsync(url, Ct)).Should().Equal(Bytes(7));
    }

    [Fact]
    public async Task A_failed_read_leaves_no_object()
    {
        await Storage.Invoking(s => s.UploadAsync("media/broken.bin", new BreakingStream(9 * 1024 * 1024), "image/png", Ct)).Should().ThrowAsync<Exception>();

        var url = await Storage.GetTemporaryUrlAsync("media/broken.bin", TimeSpan.FromMinutes(5), UrlPurpose.View, Ct);
        (await Http.GetAsync(url, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_signed_url_is_read_only()
    {
        var url = await UploadAsync("media/readonly.bin", Bytes(16));
        using var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = new ByteArrayContent(Bytes(16)) };
        request.Headers.Add("x-ms-blob-type", "BlockBlob");

        Refusals.Should().Contain((await Http.SendAsync(request, Ct)).StatusCode);
    }

    [Fact]
    public async Task The_signed_url_stops_working_after_it_expires()
    {
        await Storage.UploadAsync("media/expiring.bin", new MemoryStream(Bytes(16)), "application/octet-stream", Ct);
        var url = await Storage.GetTemporaryUrlAsync("media/expiring.bin", TimeSpan.FromSeconds(3), UrlPurpose.View, Ct);
        (await Http.GetAsync(url, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        await Task.Delay(TimeSpan.FromSeconds(5), Ct);

        Refusals.Should().Contain((await Http.GetAsync(url, Ct)).StatusCode);
    }

    [Fact]
    public async Task A_url_without_a_signature_is_refused()
    {
        var url = await UploadAsync("media/unsigned.bin", Bytes(16));
        var unsigned = new UriBuilder(url) { Query = string.Empty }.Uri;

        Refusals.Should().Contain((await Http.GetAsync(unsigned, Ct)).StatusCode);
    }

    [Fact]
    public async Task A_picture_that_can_carry_scripts_is_only_ever_handed_out_to_be_saved()
    {
        await Storage.UploadAsync("media/rysunek.svg", new MemoryStream(Bytes(16)), "image/svg+xml", Ct);
        var url = await Storage.GetTemporaryUrlAsync("media/rysunek.svg", TimeSpan.FromMinutes(5), UrlPurpose.View, Ct);

        var response = await Http.GetAsync(url, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition?.DispositionType.Should().Be("attachment", "otwarty jako strona wykonałby swój skrypt w domenie magazynu");
    }

    [Fact]
    public async Task A_download_url_returns_content_disposition_attachment()
    {
        await Storage.UploadAsync("media/download.bin", new MemoryStream(Bytes(16)), "application/octet-stream", Ct);
        var url = await Storage.GetTemporaryUrlAsync("media/download.bin", TimeSpan.FromMinutes(5), UrlPurpose.Download, Ct);

        var response = await Http.GetAsync(url, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition.Should().NotBeNull();
        response.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
    }

    [Fact]
    public async Task A_stream_url_has_no_attachment_disposition()
    {
        var url = await UploadAsync("media/stream.bin", Bytes(16));

        var response = await Http.GetAsync(url, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition?.DispositionType.Should().NotBe("attachment");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(8 * 24 * 3600)]
    public async Task A_validity_outside_zero_to_seven_days_is_rejected(int seconds)
    {
        await Storage.Invoking(s => s.GetTemporaryUrlAsync("media/any.bin", TimeSpan.FromSeconds(seconds), UrlPurpose.View, Ct))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task A_range_request_returns_206_and_the_requested_bytes()
    {
        var content = Bytes(100);
        var url = await UploadAsync("media/range.bin", content);
        using var request = new HttpRequestMessage(HttpMethod.Get, url) { Headers = { Range = new RangeHeaderValue(0, 9) } };

        var response = await Http.SendAsync(request, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        (await response.Content.ReadAsByteArrayAsync(Ct)).Should().Equal(content[..10]);
    }

    [Fact]
    public async Task A_deleted_object_is_gone_and_deleting_it_again_does_not_throw()
    {
        var url = await UploadAsync("media/deleted.bin", Bytes(16));

        await Storage.DeleteAsync("media/deleted.bin", Ct);

        (await Http.GetAsync(url, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        await Storage.Invoking(s => s.DeleteAsync("media/deleted.bin", Ct)).Should().NotThrowAsync();
    }

    [Fact]
    public async Task A_stored_object_is_read_back_with_its_size()
    {
        await UploadAsync("media/stored.bin", Bytes(3000));

        await using var stored = await Storage.OpenReadAsync("media/stored.bin", Ct);

        stored.SizeBytes.Should().Be(3000);
        using var content = new MemoryStream();
        await stored.Content.CopyToAsync(content, Ct);
        content.ToArray().Should().Equal(Bytes(3000));
    }

    [Fact]
    public async Task The_converter_reads_from_the_internal_address_and_not_the_public_one()
    {
        await UploadAsync("media/input.bin", Bytes(16));

        var input = new Uri(await Storage.GetConverterInputAsync("media/input.bin", TimeSpan.FromMinutes(5), Ct));

        input.GetLeftPart(UriPartial.Authority).Should().NotBe(new Uri(PublicEndpoint).GetLeftPart(UriPartial.Authority));
        (await Http.GetByteArrayAsync(input, Ct)).Should().Equal(Bytes(16));
    }

    [Fact]
    public async Task The_url_is_computed_for_the_public_endpoint_not_the_internal_address()
    {
        var url = await UploadAsync("media/public.bin", Bytes(16));

        url.GetLeftPart(UriPartial.Authority).Should().Be(new Uri(PublicEndpoint).GetLeftPart(UriPartial.Authority));
        (await Http.GetAsync(url, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<Uri> UploadAsync(string key, byte[] content, string contentType = "application/octet-stream")
    {
        await Storage.UploadAsync(key, new MemoryStream(content), contentType, Ct);
        return await Storage.GetTemporaryUrlAsync(key, TimeSpan.FromMinutes(5), UrlPurpose.View, Ct);
    }

    internal static byte[] Bytes(int length) => [.. Enumerable.Range(0, length).Select(i => (byte)(i % 251))];
}
