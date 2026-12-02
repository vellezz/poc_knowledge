using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.Tags;

/// <summary>Porażki tagu.</summary>
public static class TagErrors
{
    public static Failure NotFound(string code, string language) => Failure.NotFound($"Tag '{code}' ({language}) nie istnieje.");

    public static Failure InUse(DictionaryCode code, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Tag '{code}' ({language}) jest przypisany do wersji materiału.");
}
