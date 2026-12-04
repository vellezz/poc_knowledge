using Materials.Application.Common;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Reading;

public sealed record ReaderPage(ReaderSort Sort, PageRequest<ListPosition> Paging)
{
    public static Result<ReaderPage> Create(string? sort, string? cursor, int? limit)
    {
        if (!QueryParameter.OptionalEnum<ReaderSort>(sort, "sort").TryGetValue(out var requested, out var invalidSort)) return invalidSort;
        if (!PageRequest<ListPosition>.Create(limit, cursor).TryGetValue(out var paging, out var invalidPaging)) return invalidPaging;
        var order = requested ?? ReaderSort.Newest;
        if (paging.After is { } after && after.Sort != order) return PagingErrors.InvalidCursor;
        return new ReaderPage(order, paging);
    }
}
