using System.Globalization;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Application.Common;

// A parameter the caller left out is no filter; one that is given must be valid.
public static class QueryParameter
{
    public const int MaxTextLength = 200;
    private const string DateFormat = "yyyy-MM-dd";

    public static Result<T?> Optional<T>(string? text, string name, Func<string?, string, Result<T>> create)
        where T : struct
    {
        if (text is null) return Result<T?>.Success(null);
        if (!create(text, name).TryGetValue(out var value, out var failure)) return failure;
        return value;
    }

    public static Result<TEnum?> OptionalEnum<TEnum>(string? text, string name)
        where TEnum : struct, Enum
    {
        if (text is null) return Result<TEnum?>.Success(null);
        if (!EnumText.TryParse<TEnum>(text, out var value)) return Invalid($"Parametr {name} to jedna z wartości: {string.Join(", ", Enum.GetValues<TEnum>().Select(EnumText.ToText))}.");
        return value;
    }

    public static Result<DateOnly?> OptionalDate(string? text, string name)
    {
        if (text is null) return Result<DateOnly?>.Success(null);
        if (!DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return Invalid($"Parametr {name} to data w formacie RRRR-MM-DD.");
        return date;
    }

    public static Result<string?> OptionalText(string? text, string name, int maxLength = MaxTextLength)
    {
        if (text?.Length > maxLength) return Invalid($"Parametr {name} może mieć najwyżej {maxLength} znaków.");
        return Result<string?>.Success(text);
    }

    public static Failure Invalid(string message) => Failure.BadRequest(CatalogErrors.InvalidParameter, message);
}
