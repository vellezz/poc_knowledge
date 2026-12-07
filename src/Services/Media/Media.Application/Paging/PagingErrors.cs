using Media.Domain.BuildingBlocks;

namespace Media.Application.Paging;

public static class PagingErrors
{
    public const string InvalidCursorCode = "invalid_cursor";

    public const string InvalidParameterCode = "invalid_parameter";

    public static readonly Failure InvalidCursor = Failure.BadRequest(InvalidCursorCode, "Kursor jest nieczytelny albo pochodzi z innej listy.");

    public static Failure InvalidLimit(int max) => Failure.BadRequest(InvalidParameterCode, $"Parametr limit musi być od 1 do {max}.");
}
