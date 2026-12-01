using Materials.Catalog.Application.Common;
using Materials.Shared.Domain;
using Materials.Shared.Paging;

namespace Materials.Catalog.Infrastructure.Queries.Dictionaries;

/// <summary>Wspólne parametry list słownikowych „kod + język” (tag, osoba, pojęcie): limit i kursor (kod, id ostatniej pozycji).</summary>
internal static class DictionaryPaging
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    /// <summary>Parametry strony listy: rozmiar i pozycja po kursorze (kod, id ostatniej pozycji).</summary>
    public static Result<(int Take, string? AfterCode, Guid AfterId)> Parse(string? cursor, int? limit)
    {
        if (!PageLimit.TryResolve(limit, DefaultLimit, MaxLimit, out var take))
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr limit musi być dodatni.");
        }

        if (cursor is null)
        {
            return Result<(int, string?, Guid)>.Success((take, null, Guid.Empty));
        }

        if (!Cursor.TryDecode(cursor, out var code, out var id))
        {
            return Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny.");
        }

        return Result<(int, string?, Guid)>.Success((take, code, id));
    }

    /// <summary>Strona z <paramref name="take"/> + 1 wierszy: nadmiarowy wiersz oznacza, że jest następna strona.</summary>
    public static Page<TDto> ToPage<TRow, TDto>(List<TRow> rows, int take, Func<TRow, string> code, Func<TRow, Guid> id, Func<TRow, TDto> map)
    {
        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(code(page[^1]), id(page[^1])) : null;
        return new Page<TDto>([.. page.Select(map)], next);
    }
}
