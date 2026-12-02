namespace Materials.Api.Controllers.Editorial;

/// <summary>Wynik zapisu szkicu wersji materiału; nagłówek <c>ETag</c> = nowy <c>rowVersion</c>.</summary>
/// <param name="RowVersion">Nowy znacznik współbieżności (base64).</param>
/// <param name="BodyMarkdown">Treść po zapisie (z nadanymi identyfikatorami bloków).</param>
/// <param name="IsStale">Czy tłumaczenie jest nieaktualne względem źródła.</param>
public sealed record SavedVersionResponse(string RowVersion, string BodyMarkdown, bool IsStale);
