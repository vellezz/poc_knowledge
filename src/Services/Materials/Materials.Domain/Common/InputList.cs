using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Common;

internal static class InputList
{
    // An item repeats when its key occurred earlier in the list; an item without a key never repeats.
    public static (IReadOnlyList<T> Items, IReadOnlyList<ValidationError> Errors) Parse<TInput, T>(
        IReadOnlyList<TInput>? inputs, string field, int maxItems, Func<TInput, string?> key, Func<TInput, string, bool, Result<T>> create)
    {
        inputs ??= [];
        if (inputs.Count > maxItems) return ([], [FieldRules.TooLarge(field, maxItems)]);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<T>();
        var errors = new List<ValidationError>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var repeated = key(inputs[i]) is { } own && !seen.Add(own);
            if (create(inputs[i], $"{field}[{i}]", repeated).TryGetValue(out var item, out var invalid)) items.Add(item);
            else errors.AddRange(invalid.Errors);
        }

        return (items, errors);
    }

    public static (IReadOnlyList<TCode> Codes, IReadOnlyList<ValidationError> Errors) ParseCodes<TCode>(
        IReadOnlyList<string?>? codes, string field, int maxItems, Func<string?, string, Result<TCode>> create)
        => Parse(codes, field, maxItems, code => string.IsNullOrWhiteSpace(code) ? null : code.ToLowerInvariant(), (code, itemField, repeated) =>
        {
            if (string.IsNullOrWhiteSpace(code)) return Failure.Validation(ValidationError.ForField(itemField, CatalogErrorCodes.Required, "Kod nie może być pusty."));
            if (repeated) return Failure.Validation(ValidationError.ForField(itemField, CatalogErrorCodes.DuplicateValue, $"Kod '{code}' występuje więcej niż raz."));
            return create(code, itemField);
        });
}
