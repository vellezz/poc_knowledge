using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

/// <summary>
/// Klucz wpisu słownika (kod, język) z wejścia do porównania w bazie, bez sprawdzania formatu: baza porównuje go tak jak
/// dotąd (np. bez rozróżniania wielkości liter). Pusty kod albo język nie może istnieć w słowniku.
/// </summary>
internal static class DictionaryKeys
{
    public static bool TryKey(string code, string language, out DictionaryCode key, out LanguageCode lang)
    {
        if (string.IsNullOrEmpty(code) || string.IsNullOrWhiteSpace(language))
        {
            key = default;
            lang = default;
            return false;
        }

        key = DictionaryCode.FromTrusted(code);
        lang = LanguageCode.FromTrusted(language);
        return true;
    }
}
