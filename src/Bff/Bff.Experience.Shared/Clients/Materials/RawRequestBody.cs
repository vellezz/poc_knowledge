namespace Bff.Experience.Shared.Clients.Materials;

/// <summary>
/// Ciało żądania klienta przekazywane do serwisu bez zmian i bez buforowania: strumień żądania klienta (z limitem
/// rozmiaru BFF-a), ten sam <c>Content-Type</c> (także brak) i ta sama <c>Content-Length</c>, jeśli klient ją podał.
/// BFF nie wiąże ani nie waliduje ciała — nieczytelny JSON albo zły typ treści rozstrzyga serwis (400
/// <c>bad_request</c>, 415), więc kolejność błędów kontraktu zostaje zachowana, a nieznane pola i <c>null</c> docierają
/// do serwisu nietknięte. Strumień da się odczytać raz — wystarcza, bo żądań z ciałem (POST) BFF nie ponawia. Na treść
/// HTTP zamienia je <see cref="RawBodyContentSerializer"/>.
/// </summary>
public abstract class RawRequestBody(Stream content, string? contentType, long? contentLength)
{
    /// <summary>Strumień ciała żądania klienta.</summary>
    public Stream Content { get; } = content;

    /// <summary>Nagłówek <c>Content-Type</c> klienta albo <c>null</c>, gdy go nie było.</summary>
    public string? ContentType { get; } = contentType;

    /// <summary>Nagłówek <c>Content-Length</c> klienta albo <c>null</c> (ciało przesyłane kawałkami).</summary>
    public long? ContentLength { get; } = contentLength;

    /// <summary>Treść HTTP strumieniująca te same bajty z tym samym typem i długością.</summary>
    public HttpContent ToHttpContent()
    {
        var content = new StreamContent(Content);
        if (ContentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", ContentType);
        }

        content.Headers.ContentLength = ContentLength;
        return content;
    }
}
