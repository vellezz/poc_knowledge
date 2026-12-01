namespace Bff.Experience.Shared.Clients.Materials;

/// <summary>
/// Ciało żądania klienta przekazywane do serwisu bez zmian: te same bajty i ten sam <c>Content-Type</c> (także brak).
/// BFF nie wiąże ani nie waliduje ciała — nieczytelny JSON, zły typ treści albo za duże ciało rozstrzyga serwis
/// (400 <c>bad_request</c>, 415, 413), więc kolejność błędów kontraktu zostaje zachowana, a nieznane pola i <c>null</c>
/// docierają do serwisu nietknięte. Na treść HTTP zamienia je <see cref="RawBodyContentSerializer"/>.
/// </summary>
public abstract class RawRequestBody(ReadOnlyMemory<byte> content, string? contentType)
{
    /// <summary>Bajty ciała odebrane od klienta.</summary>
    public ReadOnlyMemory<byte> Content { get; } = content;

    /// <summary>Nagłówek <c>Content-Type</c> klienta albo <c>null</c>, gdy go nie było.</summary>
    public string? ContentType { get; } = contentType;

    /// <summary>Treść HTTP z tymi samymi bajtami i typem treści.</summary>
    public HttpContent ToHttpContent()
    {
        var content = new ReadOnlyMemoryContent(Content);
        if (ContentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", ContentType);
        }

        return content;
    }
}
