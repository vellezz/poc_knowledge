using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Terms;

/// <summary>Porażki pojęcia.</summary>
public static class TermErrors
{
    /// <summary>No such entry; <c>null</c> is a malformed route code or language, which cannot name any entry.</summary>
    public static Failure NotFound(DictionaryCode? code, LanguageCode? language)
        => Failure.NotFound(code is { } c && language is { } l ? $"Pojęcie '{c}' ({l}) nie istnieje." : "Pojęcie nie istnieje: kod albo język ma zły format.");

    public static Failure InUse(DictionaryCode code, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Pojęcie '{code}' ({language}) jest używane w opublikowanej wersji materiału.");
}
