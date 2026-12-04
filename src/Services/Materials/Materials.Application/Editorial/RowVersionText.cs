using System.Buffers.Binary;

namespace Materials.Application.Editorial;

public static class RowVersionText
{
    public static string Format(long rowVersion)
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(bytes, rowVersion);
        return Convert.ToBase64String(bytes);
    }

    public static bool TryParse(string text, out long rowVersion)
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        var parsed = Convert.TryFromBase64String(text, bytes, out var written) && written == sizeof(long);
        rowVersion = parsed ? BinaryPrimitives.ReadInt64BigEndian(bytes) : 0;
        return parsed;
    }
}
