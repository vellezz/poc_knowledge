namespace Materials.Shared.Http;

/// <summary>
/// Akcja zwraca nagłówek <c>ETag</c> z <c>rowVersion</c> wersji (do <c>If-Match</c> przy zapisie). Tylko opis kontraktu
/// w OpenAPI (<see cref="OpenApiSetup"/>); nagłówek ustawia projekcja odpowiedzi.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RowVersionETagAttribute : Attribute;
