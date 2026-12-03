using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Persons;

public static class PersonErrors
{
    public static Failure NotFound(DictionaryCode code, LanguageCode language)
        => Failure.NotFound($"Osoba '{code}' ({language}) nie istnieje.");

    public static Failure InUse(DictionaryCode code, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Osoba '{code}' ({language}) jest przypisana do wersji materiału.");
}
