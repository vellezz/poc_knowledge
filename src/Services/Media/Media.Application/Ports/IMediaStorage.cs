namespace Media.Application.Ports;

public interface IMediaStorage
{
    Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct);

    Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct);

    Task DeleteAsync(string key, CancellationToken ct);

    Task<StoredObject> OpenReadAsync(string key, CancellationToken ct);

    /// <summary>What the converter opens by itself, also out of order: an address inside the network of the service, or a path.</summary>
    Task<string> GetConverterInputAsync(string key, TimeSpan validFor, CancellationToken ct);
}

public sealed record StoredObject(Stream Content, long SizeBytes) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Content.DisposeAsync();
}
