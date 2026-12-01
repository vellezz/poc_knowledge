namespace Materials.Shared.Http;

/// <summary>
/// Kolejność filtrów akcji serwisu. Wszystkie działają po autoryzacji (401/403) i po wiązaniu żądania (błąd ciała to
/// wcześniej 400), w tej kolejności: użytkownik aktywności (<c>sub</c>, 401), experience i język żądania
/// (<c>invalid_experience</c>, potem <c>invalid_language</c>), błąd innego parametru zapytania lub trasy
/// (<c>bad_request</c>), <c>If-Match</c>.
/// </summary>
public static class FilterOrder
{
    public const int ActivityUser = 100;
    public const int ReaderParameters = 200;
    public const int QueryBinding = 250;
    public const int IfMatch = 300;
}
