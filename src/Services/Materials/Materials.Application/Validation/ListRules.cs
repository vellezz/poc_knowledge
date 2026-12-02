using FluentValidation;
using FluentValidation.Results;
using Materials.Application.Common;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Validation;

/// <summary>
/// Reguły list w ciele komendy, których nie da się wyrazić regułą jednego pola: limit liczby pozycji (lista ponad limit jest
/// zgłaszana raz i dalej nie jest sprawdzana) i kody bez pustych pozycji i powtórzeń. Błędy niosą ścieżki pól kontraktu.
/// </summary>
internal static class ListRules
{
    public static bool WithinLimit<T, TItem>(ValidationContext<T> context, string field, IReadOnlyList<TItem>? items, int max = ContentVersion.MaxItems)
    {
        if (items is null || items.Count <= max) return true;
        context.AddFailure(Failure(field, CatalogErrors.TooLarge, $"Lista może mieć najwyżej {max} pozycji."));
        return false;
    }

    /// <summary>Kody bez pustych pozycji i bez powtórzeń (bez rozróżniania wielkości liter, jak indeksy unikalne w bazie).</summary>
    public static void DistinctCodes<T>(ValidationContext<T> context, string field, IReadOnlyList<string>? codes)
    {
        if (codes is null || !WithinLimit(context, field, codes)) return;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < codes.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(codes[i])) context.AddFailure(Failure($"{field}[{i}]", CatalogErrors.Required, "Kod nie może być pusty."));
            else if (!seen.Add(codes[i])) context.AddFailure(Failure($"{field}[{i}]", CatalogErrors.DuplicateValue, $"Kod '{codes[i]}' występuje więcej niż raz."));
        }
    }

    public static ValidationFailure Failure(string field, string code, string message) => new(field, message) { ErrorCode = code };
}
