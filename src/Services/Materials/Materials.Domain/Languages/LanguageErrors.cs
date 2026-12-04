using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Languages;

public static class LanguageErrors
{
    public static Failure NotFound(LanguageCode code) => Failure.NotFound($"Język '{code}' nie istnieje.");

    public static Failure InUse(LanguageCode code) => Failure.Conflict(CatalogErrorCodes.InUse, $"Język '{code}' jest używany przez wersje lub słowniki.");

    public static Failure Unknown(LanguageCode code)
        => Failure.Validation(ValidationError.ForField("language", CatalogErrorCodes.UnknownLanguage, $"Język '{code}' nie istnieje w słowniku."));

    public static Failure UnknownCollation(Collation collation)
        => Failure.Validation(ValidationError.ForField("collation", CatalogErrorCodes.UnknownCollation, $"Baza danych nie zna kolacji '{collation}'."));
}
