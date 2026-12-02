using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.Persons;

/// <summary>Porażki osoby.</summary>
public static class PersonErrors
{
    public static Failure NotFound(string code, string language) => Failure.NotFound($"Osoba '{code}' ({language}) nie istnieje.");

    public static Failure InUse(DictionaryCode code, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Osoba '{code}' ({language}) jest przypisana do wersji materiału.");
}
