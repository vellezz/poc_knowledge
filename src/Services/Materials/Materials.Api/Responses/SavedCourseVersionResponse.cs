namespace Materials.Api.Responses;

/// <summary>Wynik zapisu szkicu wersji kursu; nagłówek <c>ETag</c> = nowy <c>rowVersion</c>.</summary>
/// <param name="RowVersion">Nowy znacznik współbieżności (base64).</param>
/// <param name="BodyMarkdown">Treść po zapisie (z nadanymi identyfikatorami bloków).</param>
/// <param name="IsStale">Czy tłumaczenie jest nieaktualne względem źródła.</param>
public sealed record SavedCourseVersionResponse(string RowVersion, string BodyMarkdown, bool IsStale);
