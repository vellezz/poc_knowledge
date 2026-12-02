namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Ciało odpowiedzi serwisu większe niż <see cref="MaterialsServiceOptions.MaxResponseBodyBytes"/>. Nie jest awarią
/// przejściową (nie jest ponawiane ani liczone do wyłącznika); klient dostaje 502 <c>downstream.response_too_large</c>.
/// </summary>
public sealed class DownstreamResponseTooLargeException(long limit)
    : Exception($"Odpowiedź serwisu materiałów przekracza {limit} bajtów.")
{
    public long Limit { get; } = limit;
}
