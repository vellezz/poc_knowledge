namespace Materials.Domain.Library.Common;

public static class ClientTime
{
    public static DateTimeOffset Clamp(DateTimeOffset reported, DateTimeOffset now)
    {
        var utc = reported.ToUniversalTime();
        return utc > now ? now : utc;
    }
}
