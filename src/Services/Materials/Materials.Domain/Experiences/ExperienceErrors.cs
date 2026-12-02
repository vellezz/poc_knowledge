using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Experiences;

/// <summary>Porażki experience.</summary>
public static class ExperienceErrors
{
    /// <summary>No such entry; <c>null</c> is a malformed route code, which cannot name any entry.</summary>
    public static Failure NotFound(ExperienceCode? code)
        => Failure.NotFound(code is { } c ? $"Experience '{c}' nie istnieje." : "Experience nie istnieje: kod ma zły format.");

    public static Failure InUse(ExperienceCode code)
        => Failure.Conflict(CatalogErrorCodes.InUse, $"Experience '{code}' jest używane przez wersje materiałów lub kursów.");
}
