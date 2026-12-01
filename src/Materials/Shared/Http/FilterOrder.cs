namespace Materials.Shared.Http;

/// <summary>
/// Kolejność filtrów akcji serwisu. Wszystkie działają po wiązaniu żądania (błąd wiązania to wcześniej 400), w tej
/// kolejności: użytkownik aktywności, kontekst czytelnika, <c>If-Match</c>.
/// </summary>
public static class FilterOrder
{
    public const int ActivityUser = 100;
    public const int ReaderContext = 200;
    public const int IfMatch = 300;
}
