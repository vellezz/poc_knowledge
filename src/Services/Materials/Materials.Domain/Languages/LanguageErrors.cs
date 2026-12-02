using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Languages;

/// <summary>Porażki języka.</summary>
public static class LanguageErrors
{
    /// <summary>No such entry; <c>null</c> is a malformed route code, which cannot name any entry.</summary>
    public static Failure NotFound(LanguageCode? code)
        => Failure.NotFound(code is { } c ? $"Język '{c}' nie istnieje." : "Język nie istnieje: kod ma zły format.");

    public static Failure InUse(LanguageCode code) => Failure.Conflict(CatalogErrorCodes.InUse, $"Język '{code}' jest używany przez wersje lub słowniki.");

    /// <summary>Język słownikowy wskazany w żądaniu nie istnieje (pozycja listy błędów 422, pole <c>language</c>).</summary>
    public static Failure Unknown(LanguageCode? code)
        => Failure.Validation(ValidationError.ForField("language", "unknown_language",
            code is { } c ? $"Język '{c}' nie istnieje w słowniku." : "Język nie istnieje w słowniku: kod ma zły format."));

    public static Failure UnknownCollation(string collation)
        => Failure.Validation(ValidationError.ForField("collation", "unknown_collation", $"SQL Server nie zna kolacji '{collation}'."));
}
