namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Ciało odpowiedzi serwisu wczytane przez <see cref="ResponseBufferingHandler"/>. Bajty są dostępne wprost
/// (<see cref="Body"/>), więc predykaty potoku odporności mogą je czytać dowolnie wiele razy — <c>ReadAsStream</c> zwykłej
/// treści zwraca za drugim razem ten sam, już przeczytany strumień.
/// </summary>
public sealed class BufferedResponseContent(byte[] body) : ByteArrayContent(body)
{
    public ReadOnlyMemory<byte> Body { get; } = body;
}
