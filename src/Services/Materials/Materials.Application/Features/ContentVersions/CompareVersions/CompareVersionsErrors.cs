using Materials.Application.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.CompareVersions;

public static class CompareVersionsErrors
{
    public static readonly Failure BothSidesRequired = QueryParameter.Invalid("Parametry left i right (identyfikatory wersji) są wymagane.");

    public static readonly Failure DifferentContent = Failure.BadRequest(CatalogErrors.DifferentContent, "Porównywane wersje muszą należeć do tego samego materiału.");
}
