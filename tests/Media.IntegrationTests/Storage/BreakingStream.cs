namespace Media.IntegrationTests.Storage;

/// <summary>A request body that breaks after some bytes; like a body it is read forward only and has no length.</summary>
internal sealed class BreakingStream(long breakAfter) : Stream
{
    private long _left = breakAfter;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_left == 0) throw new IOException("Przerwane wgranie.");
        var read = (int)Math.Min(count, _left);
        _left -= read;
        return read;
    }
}
