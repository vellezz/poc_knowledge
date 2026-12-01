using System.Text.RegularExpressions;
using Materials.Catalog.Domain.Markup;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Common;

/// <summary>Wspólne reguły pól: kody słownikowe, teksty wymagane i limity długości. Błędy dopisywane do listy.</summary>
internal static partial class FieldRules
{
    public const int CodeMaxLength = 64;
    public const int LanguageMaxLength = 10;
    public const int SlugMaxLength = 200;

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex CodePattern();

    /// <summary>Kod własny (slug, tag, osoba, pojęcie, experience, język): <c>^[a-z0-9-]+$</c> i limit długości.</summary>
    public static bool Code(List<ValidationError> errors, string field, string? value, int maxLength = CodeMaxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length > maxLength || !CodePattern().IsMatch(value))
        {
            errors.Add(ValidationError.ForField(field, CatalogErrors.InvalidValue,
                $"Kod musi pasować do ^[a-z0-9-]+$ i mieć najwyżej {maxLength} znaków."));
            return false;
        }

        return true;
    }

    public static void RequiredText(List<ValidationError> errors, string field, string? value, int? maxLength = null)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(ValidationError.ForField(field, CatalogErrors.Required, "Pole jest wymagane."));
            return;
        }

        MaxLength(errors, field, value, maxLength);
    }

    public static void MaxLength(List<ValidationError> errors, string field, string? value, int? maxLength)
    {
        if (value is not null && maxLength is { } max && value.Length > max)
        {
            errors.Add(ValidationError.ForField(field, CatalogErrors.TooLong, $"Pole może mieć najwyżej {max} znaków."));
        }
    }

    public static void Range(List<ValidationError> errors, string field, long? value, long min, long max = long.MaxValue)
    {
        if (value is { } v && (v < min || v > max))
        {
            var range = max == long.MaxValue ? $"co najmniej {min}" : $"od {min} do {max}";
            errors.Add(ValidationError.ForField(field, CatalogErrors.OutOfRange, $"Wartość musi być {range}."));
        }
    }

    /// <summary>Identyfikator zewnętrzny (D19): base62 GUID-a, 22 znaki.</summary>
    public static bool ExternalCode(List<ValidationError> errors, string field, string? value, out Guid id)
    {
        if (ExternalId.TryParse(value, out id))
        {
            return true;
        }

        errors.Add(ValidationError.ForField(field, CatalogErrors.InvalidCode,
            $"Kod '{value}' nie jest identyfikatorem base62 ({ExternalId.Length} znaki)."));
        return false;
    }
}
