using System.Reflection;
using Refit;

namespace Bff.Experience.Shared.Clients.Materials;

/// <summary>
/// Serializator treści klienta Refit: <see cref="RawRequestBody"/> idzie do serwisu bez zmian, wszystko inne obsługuje
/// zwykły serializator System.Text.Json (odpowiedzi nie są deserializowane — metody klienta zwracają
/// <see cref="HttpResponseMessage"/>, <c>responseTypeOverride</c> w <c>materials.refitter</c>).
/// </summary>
public sealed class RawBodyContentSerializer(IHttpContentSerializer inner) : IHttpContentSerializer
{
    public HttpContent ToHttpContent<T>(T item)
        => item is RawRequestBody raw ? raw.ToHttpContent() : inner.ToHttpContent(item);

    public Task<T?> FromHttpContentAsync<T>(HttpContent content, CancellationToken cancellationToken = default)
        => inner.FromHttpContentAsync<T>(content, cancellationToken);

    public string? GetFieldNameForProperty(PropertyInfo propertyInfo) => inner.GetFieldNameForProperty(propertyInfo);
}
