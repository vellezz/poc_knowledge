using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Terms;

public static class TermErrors
{
    public static Failure NotFound(DictionaryCode? code, LanguageCode? language)
        => Failure.NotFound(code is { } c && language is { } l ? $"Pojęcie '{c}' ({l}) nie istnieje." : "Pojęcie nie istnieje: kod albo język ma zły format.");

    public static Failure InUse(DictionaryCode code, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Pojęcie '{code}' ({language}) jest używane w opublikowanej wersji materiału.");
}
