using Media.Application.Ports;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure.Storage;

/// <summary>Files on a mounted share. The share is not reachable from outside, so the addresses lead back to this service, through a BFF.</summary>
public sealed class DfsMediaStorage(IOptions<DfsStorageOptions> options, DfsUrlSigner signer, TimeProvider clock) : IMediaStorage, IStorageProbe
{
    private static readonly TimeSpan MaxValidity = TimeSpan.FromDays(7);

    private readonly string _root = Path.GetFullPath(options.Value.RootPath);

    // The file appears under its key only when it is whole. The type is not kept: it follows from the extension of the key.
    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        var path = PathOf(key) ?? throw new ArgumentException($"Klucz '{key}' wychodzi poza katalog magazynu.", nameof(key));
        ThrowIfNotMounted();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 0, useAsync: true))
                await content.CopyToAsync(file, ct);
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    // Relative and without a leading slash: .NET on Linux reads "/v1/..." as an absolute file:// address. The BFF puts its own address in front.
    public Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(validFor, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(validFor, MaxValidity);
        var expires = clock.GetUtcNow().Add(validFor).ToUnixTimeSeconds();
        var address = $"v1/media/content/{key}?purpose={DfsUrlSigner.NameOf(purpose)}&expires={expires}&signature={signer.Sign(key, purpose, expires)}";
        return Task.FromResult(new Uri(address, UriKind.Relative));
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        if (FindPath(key) is { } path) File.Delete(path);
        return Task.CompletedTask;
    }

    public Task<StoredObject> OpenReadAsync(string key, CancellationToken ct)
    {
        var file = new FileStream(ExistingPath(key), FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0, useAsync: true);
        return Task.FromResult(new StoredObject(file, file.Length));
    }

    public Task<string> GetConverterInputAsync(string key, TimeSpan validFor, CancellationToken ct) => Task.FromResult(ExistingPath(key));

    public Task ProbeAsync(CancellationToken ct)
    {
        _ = Directory.EnumerateFileSystemEntries(_root).FirstOrDefault(); // throws when the share is missing or cannot be listed
        return Task.CompletedTask;
    }

    /// <summary>The path of an existing file, or null; a key never leads outside the root.</summary>
    public string? FindPath(string key) => PathOf(key) is { } path && File.Exists(path) ? path : null;

    private string ExistingPath(string key) => FindPath(key) ?? throw new FileNotFoundException($"Plik '{key}' nie istnieje w magazynie.");

    private string? PathOf(string key)
    {
        var path = Path.GetFullPath(Path.Combine(_root, key));
        return path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? path : null;
    }

    // Without this an upload would create the folder on the disk of the pod and the files would vanish with it.
    private void ThrowIfNotMounted()
    {
        if (!Directory.Exists(_root)) throw new DirectoryNotFoundException($"Katalog magazynu '{_root}' nie istnieje.");
    }
}
