namespace Materials.Application.BuildingBlocks.Security;

/// <summary>
/// Tożsamość systemowa przetwarzania w tle: uwierzytelniona, ze wszystkimi zakresami, bez <c>sub</c>. Rejestruje ją
/// wyłącznie Worker (konsumenci magistrali wysyłają komendy jako system); Api zna tylko użytkownika z tokenu.
/// </summary>
public sealed class SystemCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => true;

    public string? Subject => null;

    public bool HasScope(string scope) => true;
}
