using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Tags;

public static class TagErrors
{
    public static Failure NotFound(DictionaryCode code, LanguageCode language)
        => Failure.NotFound($"Tag '{code}' ({language}) nie istnieje.");

    public static Failure InUse(DictionaryCode code, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Tag '{code}' ({language}) jest przypisany do wersji materiału lub kursu.");
}
