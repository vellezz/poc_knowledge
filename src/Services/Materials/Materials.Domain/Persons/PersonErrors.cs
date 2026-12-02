using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Persons;

/// <summary>Porażki osoby.</summary>
public static class PersonErrors
{
    /// <summary>No such entry; <c>null</c> is a malformed route code or language, which cannot name any entry.</summary>
    public static Failure NotFound(DictionaryCode? code, LanguageCode? language)
        => Failure.NotFound(code is { } c && language is { } l ? $"Osoba '{c}' ({l}) nie istnieje." : "Osoba nie istnieje: kod albo język ma zły format.");

    public static Failure InUse(DictionaryCode code, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Osoba '{code}' ({language}) jest przypisana do wersji materiału.");
}
