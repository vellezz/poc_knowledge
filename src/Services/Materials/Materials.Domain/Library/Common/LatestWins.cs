namespace Materials.Domain.Library.Common;

public static class LatestWins
{
    public static bool Overrides(DateTimeOffset storedAt, DateTimeOffset eventAt) => storedAt <= eventAt;
}
