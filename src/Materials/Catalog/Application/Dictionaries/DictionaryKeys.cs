using Materials.Catalog.Application.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Dictionaries;

/// <summary>Klucz rekordów „kod + język” (tag, osoba, pojęcie) i wspólne parametry list słownikowych.</summary>
internal static class DictionaryKeys
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    /// <summary>
    /// Sprawdza kod (<c>^[a-z0-9-]+$</c>, do 64 znaków) i istnienie języka; zwraca kod języka ze słownika
    /// albo <c>null</c>, gdy dopisano błąd.
    /// </summary>
    public static async Task<string?> ValidateAsync(CatalogDbContext db, string code, string language, List<ValidationError> errors, CancellationToken ct)
    {
        FieldRules.Code(errors, "code", code);
        var languageCode = await LanguageCodeAsync(db, language, ct);
        if (languageCode is null)
        {
            errors.Add(ValidationError.ForField("language", CatalogErrors.UnknownLanguage, $"Język '{language}' nie istnieje w słowniku."));
        }

        return languageCode;
    }

    public static Task<string?> LanguageCodeAsync(CatalogDbContext db, string language, CancellationToken ct)
        => db.Languages.Where(l => l.Code == language).Select(l => l.Code).SingleOrDefaultAsync(ct);

    /// <summary>Parametry strony listy: rozmiar i pozycja po kursorze (kod, id ostatniej pozycji).</summary>
    public static Result<(int Take, string? AfterCode, Guid AfterId)> Paging(string? cursor, int? limit)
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
