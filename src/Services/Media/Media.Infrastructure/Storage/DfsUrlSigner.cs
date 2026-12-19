using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Media.Application.Ports;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure.Storage;

/// <summary>Signs the addresses of the files of a share the way S3 signs its own: whoever has the address reads this one file until it expires.</summary>
public sealed class DfsUrlSigner(IOptions<DfsStorageOptions> options, TimeProvider clock)
{
    private readonly byte[] _key = Encoding.UTF8.GetBytes(options.Value.UrlSigningKey);

    public string Sign(string key, UrlPurpose purpose, long expires) => Base64Url.EncodeToString(Hash(key, NameOf(purpose), expires));

    public bool IsValid(string key, string? purpose, long expires, string? signature)
    {
        if (purpose is null || signature is null) return false;
        if (expires <= clock.GetUtcNow().ToUnixTimeSeconds()) return false;
        var expected = Base64Url.EncodeToString(Hash(key, purpose, expires));
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(signature));
    }

    public static string NameOf(UrlPurpose purpose) => purpose == UrlPurpose.Download ? "download" : "view";

    private byte[] Hash(string key, string purpose, long expires) => HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{key}\n{purpose}\n{expires}"));
}
