namespace Materials.Application.BuildingBlocks.Security;

/// <summary>
/// Tożsamość systemowa przetwarzania w tle (konsumenci komunikatów): uwierzytelniona, ze wszystkimi zakresami, bez <c>sub</c>.
/// Wybierana jawnie przez <see cref="ProcessingIdentity.UseSystemIdentity"/>; nigdy domyślnie.
/// </summary>
public sealed class SystemCurrentUser : ICurrentUser
{
    public static readonly SystemCurrentUser Instance = new();

    private SystemCurrentUser()
    {
    }

    public bool IsAuthenticated => true;

    public string? Subject => null;

    public bool HasScope(string scope) => true;
}
