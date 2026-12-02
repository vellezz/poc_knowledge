using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.Experiences;

/// <summary>Porażki experience.</summary>
public static class ExperienceErrors
{
    public static Failure NotFound(string code) => Failure.NotFound($"Experience '{code}' nie istnieje.");

    public static Failure InUse(DictionaryCode code)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Experience '{code}' jest używane przez wersje materiałów lub kursów.");
}
