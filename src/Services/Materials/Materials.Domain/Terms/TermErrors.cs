using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Terms;

public static class TermErrors
{
    public static Failure NotFound(DictionaryCode code, LanguageCode language)
        => Failure.NotFound($"Pojęcie '{code}' ({language}) nie istnieje.");

    public static Failure InUse(DictionaryCode code, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Pojęcie '{code}' ({language}) jest używane w opublikowanej wersji materiału lub kursu.");
}
