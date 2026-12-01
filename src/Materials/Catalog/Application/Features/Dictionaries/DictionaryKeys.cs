using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Klucz wpisów „kod + język” (tag, osoba, pojęcie): sprawdzenie kodu i istnienia języka.</summary>
internal static class DictionaryKeys
{
    /// <summary>
    /// Sprawdza kod (<c>^[a-z0-9-]+$</c>, do 64 znaków) i istnienie języka; zwraca kod i język ze słownika albo
    /// <c>null</c>, gdy dopisano błąd.
    /// </summary>
    public static async Task<(DictionaryCode Code, LanguageCode Language)?> ValidateAsync(
        IReferenceDirectory directory, string code, string language, List<ValidationError> errors, CancellationToken ct)
    {
        var dictionaryCode = DictionaryCode.Create(code);
        if (!dictionaryCode.IsSuccess)
        {
            errors.AddRange(dictionaryCode.Failure!.Errors);
        }

        var languageCode = await directory.FindLanguageAsync(language, ct);
        if (languageCode is null)
        {
            errors.Add(ValidationError.ForField("language", CatalogErrors.UnknownLanguage, $"Język '{language}' nie istnieje w słowniku."));
        }

        return dictionaryCode.IsSuccess && languageCode is { } found ? (dictionaryCode.Value, found) : null;
    }
}
