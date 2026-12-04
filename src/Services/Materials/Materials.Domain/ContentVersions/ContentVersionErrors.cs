using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Workflow;

namespace Materials.Domain.ContentVersions;

public static class ContentVersionErrors
{
    public static readonly Failure CompletionConditionRequired = Failure.Conflict(CatalogErrorCodes.CompletionConditionRequired,
        "Publikacja wymaga warunku ukończenia: progu przewinięcia albo odwołania wymaganego do ukończenia.");

    public static Failure OpenVersionExists(LanguageCode language) => EditorialVersionErrors.OpenVersionExists("Materiał", language);

    public static Failure UnknownSourceVersion(Guid sourceId)
        => Failure.Validation(ValidationError.ForField("fromVersionId", CatalogErrorCodes.UnknownVersion, $"Wersja {sourceId} nie należy do tego materiału."));
}
