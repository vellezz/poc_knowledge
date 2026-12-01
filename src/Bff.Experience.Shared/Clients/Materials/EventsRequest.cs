namespace Bff.Experience.Shared.Clients.Materials;

/// <summary>
/// Ciało <c>POST /v1/me/events</c>. Typ o nazwie z OpenAPI, ale napisany ręcznie (kontrakty nie są generowane —
/// <c>generateContracts: false</c> w <c>materials.refitter</c>): BFF przekazuje ciało klienta bajt w bajt.
/// </summary>
public sealed class EventsRequest(ReadOnlyMemory<byte> content, string? contentType) : RawRequestBody(content, contentType);
