namespace Materials.Activity.Domain.Common;

/// <summary>
/// Czas zgłoszony przez klienta (telefon, także offline) albo inny serwis: niezaufany, bez dolnej granicy. Liczy się w UTC,
/// a czas z przyszłości jest przycinany do czasu serwera.
/// </summary>
public static class ClientTime
{
    public static DateTimeOffset Clamp(DateTimeOffset reported, DateTimeOffset now)
    {
        var utc = reported.ToUniversalTime();
        return utc > now ? now : utc;
    }
}
