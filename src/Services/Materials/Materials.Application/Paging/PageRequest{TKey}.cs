using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Paging;

public sealed record PageRequest<TKey>(int Limit, TKey? After)
    where TKey : class
{
    public static Result<PageRequest<TKey>> Create(int? limit, string? cursor, int defaultLimit = PageLimit.Default, int maxLimit = PageLimit.Max)
    {
        var take = limit ?? defaultLimit;
        if (take < 1 || take > maxLimit) return PagingErrors.InvalidLimit(maxLimit);
        if (cursor is null) return new PageRequest<TKey>(take, null);
        if (!Cursor.TryDecode<TKey>(cursor, out var after)) return PagingErrors.InvalidCursor;
        return new PageRequest<TKey>(take, after);
    }

    // A list reads Limit + 1 rows; the extra row only tells that a next page exists.
    public string? NextCursor<TRow>(IReadOnlyList<TRow> rows, Func<TRow, TKey> key)
    {
        return rows.Count > Limit ? Cursor.Encode(key(rows[Limit - 1])) : null;
    }
}
