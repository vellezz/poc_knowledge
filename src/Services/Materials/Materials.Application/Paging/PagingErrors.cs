using Materials.Application.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Paging;

public static class PagingErrors
{
    public static readonly Failure InvalidCursor = Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny albo pochodzi z innej listy.");

    public static Failure InvalidLimit(int max) => Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr limit musi być od 1 do {max}.");
}
