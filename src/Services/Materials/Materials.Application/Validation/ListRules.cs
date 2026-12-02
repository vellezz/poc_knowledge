using FluentValidation;
using Materials.Application.Common;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Validation;

/// <summary>
/// Reguły list w ciele komendy: limit liczby pozycji (lista ponad limit jest zgłaszana raz i nie jest sprawdzana pozycja po
/// pozycji), kod bez pustych pozycji i powtórzeń oraz pozycja niepowtarzająca wcześniejszej (błąd na ścieżce powtórzonej
/// pozycji, np. <c>tags[2]</c>).
/// </summary>
internal static class ListRules
{
    public static bool IsWithinLimit<TItem>(IReadOnlyList<TItem>? items, int max = ContentVersion.MaxItems) => items is null || items.Count <= max;

    public static IRuleBuilderOptions<T, IReadOnlyList<TItem>?> WithinLimit<T, TItem>(this IRuleBuilder<T, IReadOnlyList<TItem>?> rule, int max = ContentVersion.MaxItems)
        => rule.Must(items => IsWithinLimit(items, max)).WithErrorCode(CatalogErrors.TooLarge).WithMessage($"Lista może mieć najwyżej {max} pozycji.");

    /// <summary>Kod słownikowy na liście: niepusty i niepowtórzony (bez rozróżniania wielkości liter, jak indeksy w bazie).</summary>
    public static IRuleBuilderOptions<T, string> DistinctCode<T>(this IRuleBuilder<T, string> rule, Func<T, IReadOnlyList<string>?> list)
        => rule
            .Must(code => !string.IsNullOrWhiteSpace(code)).WithErrorCode(CatalogErrors.Required).WithMessage("Kod nie może być pusty.")
            .NotRepeatedEarlier(list, code => string.IsNullOrWhiteSpace(code) ? null : code.ToLowerInvariant())
            .WithMessage((_, code) => $"Kod '{code}' występuje więcej niż raz.");

    /// <summary>
    /// Pozycja nie powtarza żadnej wcześniejszej pozycji listy (porównanie kluczy). Pozycja bez klucza (niepoprawna) nie jest
    /// porównywana; jej błąd zgłaszają reguły pól.
    /// </summary>
    public static IRuleBuilderOptions<T, TItem> NotRepeatedEarlier<T, TItem>(
        this IRuleBuilder<T, TItem> rule, Func<T, IReadOnlyList<TItem>?> list, Func<TItem, string?> key)
        => rule.Must((root, item, context) => key(item) is not { } own
                || !(list(root) ?? []).Take(CollectionIndex(context)).Any(earlier => key(earlier) == own))
            .WithErrorCode(CatalogErrors.DuplicateValue);

    /// <summary>Indeks bieżącej pozycji w <c>RuleForEach</c> (wartość zastępcza <c>{CollectionIndex}</c> FluentValidation).</summary>
    private static int CollectionIndex<T>(ValidationContext<T> context) => (int)context.MessageFormatter.PlaceholderValues["CollectionIndex"];
}
