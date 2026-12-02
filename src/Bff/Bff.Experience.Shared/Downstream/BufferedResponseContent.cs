namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Ciało odpowiedzi serwisu wczytane przez <see cref="ResponseBufferingHandler"/>. Bajty są dostępne wprost
/// (<see cref="Body"/>), więc predykaty potoku odporności mogą je czytać dowolnie wiele razy — <c>ReadAsStream</c> zwykłej
/// treści zwraca za drugim razem ten sam, już przeczytany strumień. Bufor może być dłuższy niż ciało (pierwsze
/// <c>count</c> bajtów) — bez dodatkowej kopii.
/// </summary>
public sealed class BufferedResponseContent(byte[] buffer, int count) : ByteArrayContent(buffer, 0, count)
{
    public BufferedResponseContent(byte[] body)
        : this(body, body.Length)
    {
    }

    public ReadOnlyMemory<byte> Body { get; } = buffer.AsMemory(0, count);
}
