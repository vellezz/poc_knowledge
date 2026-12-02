namespace Materials.Api.Http;

/// <summary>
/// Kolejność filtrów akcji serwisu. Oba działają po autoryzacji (401/403) i po wiązaniu żądania (błąd ciała to wcześniej
/// 400), w tej kolejności: błąd parametru zapytania lub trasy (<c>bad_request</c>), potem <c>If-Match</c>. Reguły
/// przypadku użycia (użytkownik żądania, experience i język, walidacja) sprawdza potok i handler.
/// </summary>
public static class FilterOrder
{
    public const int QueryBinding = 250;
    public const int IfMatch = 300;
}
