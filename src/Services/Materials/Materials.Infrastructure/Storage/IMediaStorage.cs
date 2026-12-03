namespace Materials.Infrastructure.Storage;

public interface IMediaStorage
{
    Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct);

    Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct);

    Task DeleteAsync(string key, CancellationToken ct);
}
