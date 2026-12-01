using Microsoft.AspNetCore.Http;

namespace Bff.Experience.Shared.Http;

/// <summary>
/// Strumień ciała żądania klienta z limitem rozmiaru: po przekroczeniu <c>maxBytes</c> rzuca
/// <see cref="BadHttpRequestException"/> 413 (jak Kestrel), co obsługa wyjątków zamienia na problem
/// <c>payload_too_large</c>. Działa niezależnie od serwera (Kestrel pilnuje tego samego przez
/// <c>IHttpMaxRequestBodySizeFeature</c>, serwer testowy nie) i dla ciała bez <c>Content-Length</c>.
/// </summary>
public sealed class LimitedRequestBodyStream(Stream inner, long maxBytes) : Stream
{
    private long _read;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => _read;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        => Count(await inner.ReadAsync(buffer, cancellationToken));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private int Count(int read)
    {
        _read += read;
        if (_read > maxBytes)
        {
            throw new BadHttpRequestException($"Ciało żądania może mieć najwyżej {maxBytes} bajtów.", StatusCodes.Status413PayloadTooLarge);
        }

        return read;
    }
}
