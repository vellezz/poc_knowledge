namespace Materials.Api.Controllers.Editorial;

/// <summary>Odpowiedź 201 utworzenia wersji materiału albo kursu; nagłówek <c>ETag</c> = <c>rowVersion</c>.</summary>
/// <param name="Id">Identyfikator wersji.</param>
/// <param name="VersionNo">Numer wersji w linii języka.</param>
/// <param name="RowVersion">Znacznik współbieżności (base64) do nagłówka <c>If-Match</c> przy zapisie.</param>
public sealed record VersionCreatedResponse(Guid Id, int VersionNo, string RowVersion);
