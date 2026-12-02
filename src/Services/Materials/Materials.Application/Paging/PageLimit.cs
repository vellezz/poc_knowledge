namespace Materials.Application.Paging;

public static class PageLimit
{
    public static bool TryResolve(int? requested, int defaultLimit, int maxLimit, out int limit)
    {
        limit = Math.Min(requested ?? defaultLimit, maxLimit);
        return limit >= 1;
    }
}
