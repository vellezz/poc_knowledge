namespace Materials.Application.BuildingBlocks.Security;

/// <summary>
/// Tożsamość, w której działa bieżący zakres DI: domyślnie użytkownik żądania HTTP; konsument komunikatów przełącza swój
/// zakres na <see cref="SystemCurrentUser"/> jawnie, zanim wyśle komendę. Konsumenci działają jeszcze w procesie Api;
/// T4 przenosi ich do Workera, który rejestruje tożsamość systemową wprost.
/// </summary>
public sealed class ProcessingIdentity
{
    public bool IsSystem { get; private set; }

    public void UseSystemIdentity() => IsSystem = true;
}
