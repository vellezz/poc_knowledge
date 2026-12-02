using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Tags;

/// <summary>Porażki tagu.</summary>
public static class TagErrors
{
    /// <summary>No such entry; <c>null</c> is a malformed route code or language, which cannot name any entry.</summary>
    public static Failure NotFound(DictionaryCode? code, LanguageCode? language)
        => Failure.NotFound(code is { } c && language is { } l ? $"Tag '{c}' ({l}) nie istnieje." : "Tag nie istnieje: kod albo język ma zły format.");

    public static Failure InUse(DictionaryCode code, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Tag '{code}' ({language}) jest przypisany do wersji materiału.");
}
