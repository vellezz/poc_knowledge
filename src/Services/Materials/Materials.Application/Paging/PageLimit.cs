namespace Materials.Application.Paging;

/// <summary>Rozmiar strony: domyślny, gdy nie podano; większy niż maksymalny jest przycinany; mniejszy niż 1 jest błędem.</summary>
public static class PageLimit
{
    public static bool TryResolve(int? requested, int defaultLimit, int maxLimit, out int limit)
    {
        limit = Math.Min(requested ?? defaultLimit, maxLimit);
        return limit >= 1;
    }
}
