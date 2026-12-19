using Media.Application.Ports;
using Media.Infrastructure.Storage;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Media.IntegrationTests.Storage;

public sealed class DfsMediaStorageTests : IDisposable
{
    private const string Key = "materials/M/sen-C.png";

    private readonly string _parent = Directory.CreateTempSubdirectory("media-dfs-").FullName;
    private readonly string _root;
    private readonly DfsMediaStorage _storage;

    public DfsMediaStorageTests()
    {
        _root = Directory.CreateDirectory(Path.Combine(_parent, "share")).FullName;
        _storage = Create(_root);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_parent, recursive: true);

    [Fact]
    public async Task An_uploaded_file_is_under_its_key_and_no_temporary_file_is_left()
    {
        await _storage.UploadAsync(Key, new MemoryStream([1, 2, 3]), "image/png", Ct);

        Files().Should().Equal(Key);
        (await File.ReadAllBytesAsync(_storage.FindPath(Key)!, Ct)).Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task A_failed_read_leaves_neither_the_file_nor_a_temporary_one()
    {
        await _storage.Invoking(s => s.UploadAsync(Key, new BreakingStream(1024 * 1024), "image/png", Ct)).Should().ThrowAsync<IOException>();

        Files().Should().BeEmpty();
    }

    [Fact]
    public async Task A_failed_replacement_keeps_the_old_file()
    {
        await _storage.UploadAsync(Key, new MemoryStream([1]), "image/png", Ct);

        await _storage.Invoking(s => s.UploadAsync(Key, new BreakingStream(10), "image/png", Ct)).Should().ThrowAsync<IOException>();

        (await File.ReadAllBytesAsync(_storage.FindPath(Key)!, Ct)).Should().Equal(1);
    }

    [Fact]
    public async Task A_second_upload_replaces_the_file()
    {
        await _storage.UploadAsync(Key, new MemoryStream([1, 2, 3]), "image/png", Ct);
        await _storage.UploadAsync(Key, new MemoryStream([9]), "image/png", Ct);

        (await File.ReadAllBytesAsync(_storage.FindPath(Key)!, Ct)).Should().Equal(9);
    }

    [Fact]
    public async Task A_deleted_file_is_gone_and_deleting_a_missing_key_does_not_throw()
    {
        await _storage.UploadAsync(Key, new MemoryStream([1]), "image/png", Ct);

        await _storage.DeleteAsync(Key, Ct);

        _storage.FindPath(Key).Should().BeNull();
        await _storage.Invoking(s => s.DeleteAsync(Key, Ct)).Should().NotThrowAsync();
        await _storage.Invoking(s => s.DeleteAsync("no/such/folder.png", Ct)).Should().NotThrowAsync();
    }

    [Fact]
    public async Task A_stored_file_is_read_back_and_the_converter_gets_its_path()
    {
        await _storage.UploadAsync(Key, new MemoryStream([1, 2, 3]), "audio/mpeg", Ct);

        await using (var stored = await _storage.OpenReadAsync(Key, Ct))
        {
            stored.SizeBytes.Should().Be(3);
            stored.Content.ReadByte().Should().Be(1);
        }

        (await _storage.GetConverterInputAsync(Key, TimeSpan.FromMinutes(5), Ct)).Should().Be(_storage.FindPath(Key));
        await _storage.Invoking(s => s.GetConverterInputAsync("brak.mp3", TimeSpan.FromMinutes(5), Ct)).Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task The_address_is_relative_without_a_leading_slash()
    {
        var url = await _storage.GetTemporaryUrlAsync(Key, TimeSpan.FromMinutes(5), UrlPurpose.View, Ct);

        url.IsAbsoluteUri.Should().BeFalse();
        url.OriginalString.Should().StartWith($"v1/media/content/{Key}?purpose=view&expires=");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8 * 24 * 3600)]
    public async Task A_validity_outside_zero_to_seven_days_is_rejected(int seconds)
    {
        await _storage.Invoking(s => s.GetTemporaryUrlAsync(Key, TimeSpan.FromSeconds(seconds), UrlPurpose.View, Ct))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("/etc/passwd")]
    [InlineData("a/../../x")]
    public async Task A_key_outside_the_root_is_not_found(string key)
    {
        await File.WriteAllTextAsync(Path.Combine(_parent, "x"), "poza katalogiem", Ct);

        _storage.FindPath(key).Should().BeNull();
        await _storage.Invoking(s => s.UploadAsync(key, new MemoryStream([1]), "image/png", Ct)).Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task A_missing_root_is_unhealthy_and_is_not_created_by_an_upload()
    {
        var missing = Path.Combine(_root, "niezamontowany");
        var storage = Create(missing);
        var check = new StorageHealthCheck(storage);

        var result = await check.CheckHealthAsync(
            new HealthCheckContext { Registration = new HealthCheckRegistration(StorageHealthCheck.Name, check, null, null) }, Ct);

        result.Status.Should().Be(HealthStatus.Unhealthy);
        await storage.Invoking(s => s.UploadAsync(Key, new MemoryStream([1]), "image/png", Ct)).Should().ThrowAsync<DirectoryNotFoundException>();
        Directory.Exists(missing).Should().BeFalse();
    }

    private static DfsMediaStorage Create(string root)
    {
        var options = Options.Create(new DfsStorageOptions { RootPath = root, UrlSigningKey = new string('k', 32) });
        return new DfsMediaStorage(options, new DfsUrlSigner(options, TimeProvider.System), TimeProvider.System);
    }

    private IEnumerable<string> Files()
        => Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(_root, f).Replace('\\', '/'));
}
