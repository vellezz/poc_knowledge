namespace Bff.Experience.Shared.Clients.Materials;

/// <summary>
/// Ciało <c>POST /v1/catalog/contents/batch</c>. Typ o nazwie z OpenAPI, ale napisany ręcznie (kontrakty nie są
/// generowane — <c>generateContracts: false</c> w <c>materials.refitter</c>): BFF przekazuje ciało klienta bajt w bajt, strumieniowo.
/// </summary>
public sealed class ContentBatchRequest(Stream content, string? contentType, long? contentLength)
    : RawRequestBody(content, contentType, contentLength);
