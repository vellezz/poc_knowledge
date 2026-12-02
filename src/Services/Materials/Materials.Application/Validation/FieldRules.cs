using FluentValidation;
using Materials.Application.Common;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Application.Validation;

/// <summary>
/// Reguły kształtu pól wspólne dla walidatorów przypadków użycia, z kodami i opisami kontraktu 422: tekst wymagany,
/// limit długości, zakres liczby, kod własny (<c>^[a-z0-9-]+$</c>) i kod zewnętrzny (base62, D19). Limity pochodzą z domeny.
/// </summary>
internal static class FieldRules
{
    public static IRuleBuilderOptions<T, string?> RequiredText<T>(this IRuleBuilder<T, string?> rule, int? maxLength = null)
        => rule
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithErrorCode(CatalogErrors.Required).WithMessage("Pole jest wymagane.")
            .Must(value => string.IsNullOrWhiteSpace(value) || maxLength is not { } max || value.Length <= max)
            .WithErrorCode(CatalogErrors.TooLong).WithMessage($"Pole może mieć najwyżej {maxLength} znaków.");

    public static IRuleBuilderOptions<T, string?> MaxLengthText<T>(this IRuleBuilder<T, string?> rule, int maxLength)
        => rule.Must(value => value is null || value.Length <= maxLength)
            .WithErrorCode(CatalogErrors.TooLong).WithMessage($"Pole może mieć najwyżej {maxLength} znaków.");

    public static IRuleBuilderOptions<T, long?> AtLeast<T>(this IRuleBuilder<T, long?> rule, long min)
        => rule.Must(value => value is not { } v || v >= min)
            .WithErrorCode(CatalogErrors.OutOfRange).WithMessage($"Wartość musi być co najmniej {min}.");

    public static IRuleBuilderOptions<T, int?> AtLeast<T>(this IRuleBuilder<T, int?> rule, int min)
        => rule.Must(value => value is not { } v || v >= min)
            .WithErrorCode(CatalogErrors.OutOfRange).WithMessage($"Wartość musi być co najmniej {min}.");

    /// <summary>Kod własny (slug, tag, osoba, pojęcie, experience, język): <c>^[a-z0-9-]+$</c> i limit długości.</summary>
    public static IRuleBuilderOptions<T, string?> WellFormedCode<T>(this IRuleBuilder<T, string?> rule, string field, int maxLength = CodeFormat.DefaultMaxLength)
    {
        var violation = CodeFormat.Violation(field, maxLength);
        return rule.Must(value => CodeFormat.IsWellFormed(value, maxLength)).WithErrorCode(violation.Code).WithMessage(violation.Message);
    }

    /// <summary>
    /// A route code the controller turned into a code type; <c>null</c> is malformed text, reported with the same field error as
    /// <see cref="WellFormedCode{T}"/>.
    /// </summary>
    public static IRuleBuilderOptions<T, TCode?> WellFormedCode<T, TCode>(this IRuleBuilder<T, TCode?> rule, string field, int maxLength)
        where TCode : struct
    {
        var violation = CodeFormat.Violation(field, maxLength);
        return rule.Must(value => value is not null).WithErrorCode(violation.Code).WithMessage(violation.Message);
    }

    /// <summary>Identyfikator zewnętrzny (D19): base62 GUID-a, 22 znaki.</summary>
    public static IRuleBuilderOptions<T, string?> ExternalCode<T>(this IRuleBuilder<T, string?> rule)
        => rule.Must(value => ExternalId.TryParse(value, out _))
            .WithErrorCode(CatalogErrors.InvalidCode).WithMessage((_, value) => $"Kod '{value}' nie jest identyfikatorem base62 ({ExternalId.Length} znaki).");

    /// <summary>Komentarz operacji obiegu (po obcięciu) do <see cref="Domain.Workflow.EditorialVersion{TId}.MaxCommentLength"/> znaków.</summary>
    public static IRuleBuilderOptions<T, string?> WorkflowComment<T>(this IRuleBuilder<T, string?> rule)
        => rule.Must(value => value is null || value.Trim().Length <= Domain.ContentVersions.ContentVersion.MaxCommentLength)
            .WithErrorCode(CatalogErrors.TooLong)
            .WithMessage($"Komentarz może mieć najwyżej {Domain.ContentVersions.ContentVersion.MaxCommentLength} znaków.");
}
