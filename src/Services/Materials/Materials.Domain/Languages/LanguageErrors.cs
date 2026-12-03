using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Languages;

public static class LanguageErrors
{
    public static Failure NotFound(LanguageCode? code)
        => Failure.NotFound(code is { } c ? $"Język '{c}' nie istnieje." : "Język nie istnieje: kod ma zły format.");

    public static Failure InUse(LanguageCode code) => Failure.Conflict(CatalogErrorCodes.InUse, $"Język '{code}' jest używany przez wersje lub słowniki.");

    public static Failure Unknown(LanguageCode? code)
        => Failure.Validation(ValidationError.ForField("language", CatalogErrorCodes.UnknownLanguage,
            code is { } c ? $"Język '{c}' nie istnieje w słowniku." : "Język nie istnieje w słowniku: kod ma zły format."));

    public static Failure UnknownCollation(Collation collation)
        => Failure.Validation(ValidationError.ForField("collation", CatalogErrorCodes.UnknownCollation, $"Baza danych nie zna kolacji '{collation}'."));
}
