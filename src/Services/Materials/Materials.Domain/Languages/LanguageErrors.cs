using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.Languages;

/// <summary>Porażki języka.</summary>
public static class LanguageErrors
{
    public static Failure NotFound(string code) => Failure.NotFound($"Język '{code}' nie istnieje.");

    public static Failure InUse(LanguageCode code) => Failure.Conflict(CatalogErrorCodes.InUse, $"Język '{code}' jest używany przez wersje lub słowniki.");

    /// <summary>Język słownikowy wskazany w żądaniu nie istnieje (pozycja listy błędów 422, pole <c>language</c>).</summary>
    public static Failure Unknown(string? code)
        => Failure.Validation(ValidationError.ForField("language", "unknown_language", $"Język '{code}' nie istnieje w słowniku."));

    public static Failure UnknownCollation(string collation)
        => Failure.Validation(ValidationError.ForField("collation", "unknown_collation", $"SQL Server nie zna kolacji '{collation}'."));
}
