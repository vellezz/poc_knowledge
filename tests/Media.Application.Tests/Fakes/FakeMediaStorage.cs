namespace Media.Application.Tests.Fakes;

internal sealed class FakeMediaStorage : IMediaStorage
{
    public Dictionary<string, (byte[] Bytes, string ContentType)> Objects { get; } = [];

    public List<(string Key, TimeSpan ValidFor, UrlPurpose Purpose)> UrlRequests { get; } = [];

    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct); // a failed read stores nothing, like an aborted upload
        Objects[key] = (buffer.ToArray(), contentType);
    }

    public Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct)
    {
        UrlRequests.Add((key, validFor, purpose));
        return Task.FromResult(new Uri($"https://storage.test/{key}?purpose={purpose}&valid={validFor.TotalMinutes}"));
    }

    private readonly Dictionary<string, Stream> _opened = [];

    public Task<StoredObject> OpenReadAsync(string key, CancellationToken ct)
    {
        var bytes = Objects[key].Bytes;
        _opened[key] = new MemoryStream(bytes);
        return Task.FromResult(new StoredObject(_opened[key], bytes.Length));
    }

    public Task<string> GetConverterInputAsync(string key, TimeSpan validFor, CancellationToken ct) => Task.FromResult($"input:{key}");

    /// <summary>Thrown by a removal.</summary>
    public Exception? DeleteFails { get; set; }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        if (DeleteFails is not null) throw DeleteFails;
        if (_opened.TryGetValue(key, out var opened) && opened.CanRead) throw new IOException("plik jest otwarty"); // as on a share
        Objects.Remove(key);
        return Task.CompletedTask;
    }
}
