namespace Materials.Catalog.Application.Features.Reading;

/// <summary>
/// Kontekst odczytu czytelnika: experience z tokenu, język z <c>Accept-Language</c>, użytkownik z <c>sub</c> (jeśli jest).
/// Ustala go host raz na żądanie; moduł nie zagląda do HTTP.
/// </summary>
public sealed record ReaderContext(string Experience, string Language, string? UserId);
