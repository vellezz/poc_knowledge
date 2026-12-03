using Materials.Domain.BuildingBlocks;
using Materials.Domain.Markup;

namespace Materials.Domain.Common;

internal static class FieldRules
{
    public static IEnumerable<ValidationError> Required(string field, string? value, int? maxLength = null)
    {
        if (string.IsNullOrWhiteSpace(value)) yield return ValidationError.ForField(field, CatalogErrorCodes.Required, "Pole jest wymagane.");
        else if (maxLength is { } max && value.Length > max) yield return TooLong(field, max);
    }

    public static IEnumerable<ValidationError> MaxLength(string field, string? value, int maxLength)
    {
        if (value is not null && value.Length > maxLength) yield return TooLong(field, maxLength);
    }

    public static IEnumerable<ValidationError> AtLeast(string field, long? value, long min)
    {
        if (value < min) yield return ValidationError.ForField(field, CatalogErrorCodes.OutOfRange, $"Wartość musi być co najmniej {min}.");
    }

    public static IEnumerable<ValidationError> Between(string field, long? value, long min, long max)
    {
        if (value < min || value > max) yield return ValidationError.ForField(field, CatalogErrorCodes.OutOfRange, $"Wartość musi być od {min} do {max}.");
    }

    public static IEnumerable<ValidationError> ExternalCode(string field, string? value)
    {
        if (!ExternalId.TryParse(value, out _))
        {
            yield return ValidationError.ForField(field, CatalogErrorCodes.InvalidCode, $"Kod '{value}' nie jest identyfikatorem base62 ({ExternalId.Length} znaki).");
        }
    }

    public static ValidationError TooLarge(string field, int max)
        => ValidationError.ForField(field, CatalogErrorCodes.TooLarge, $"Lista może mieć najwyżej {max} pozycji.");

    private static ValidationError TooLong(string field, int maxLength)
        => ValidationError.ForField(field, CatalogErrorCodes.TooLong, $"Pole może mieć najwyżej {maxLength} znaków.");
}
