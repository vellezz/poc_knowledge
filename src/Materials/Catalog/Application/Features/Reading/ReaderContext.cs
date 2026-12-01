namespace Materials.Catalog.Application.Features.Reading;

/// <summary>
/// Kontekst odczytu czytelnika: experience i język z jawnych parametrów żądania (podaje je BFF; oba sprawdzone ze
/// słownikiem przed handlerem), użytkownik z <c>sub</c> (jeśli jest). Moduł nie zagląda do HTTP.
/// </summary>
public sealed record ReaderContext(string Experience, string Language, string? UserId);
