using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

/// <summary>
/// Pozycja „co dalej”: rodzaj <c>quiz|exercise|test|tool</c>, kod base62, etykieta do limitu, rola <c>checks|suggests</c>
/// (opcjonalna), wymagane do ukończenia tylko dla quizu.
/// </summary>
internal sealed class FollowUpItemValidator : AbstractValidator<FollowUpItem>
{
    public FollowUpItemValidator()
    {
        RuleFor(f => f.Kind).Must(IsFollowUpKind).WithErrorCode(CatalogErrors.InvalidValue).WithMessage("Rodzaj to quiz, exercise, test albo tool.");
        RuleFor(f => f.Code).ExternalCode();
        RuleFor(f => f.Label).MaxLengthText(ContentVersion.LabelMaxLength);
        RuleFor(f => f.Role).Must(role => EnumText.TryParse<ReferenceRole>(role, out _)).When(f => f.Role is not null)
            .WithErrorCode(CatalogErrors.InvalidValue).WithMessage("Rola to checks albo suggests.");
        RuleFor(f => f.RequiredForCompletion).Must(required => !required)
            .When(f => IsFollowUpKind(f.Kind) && EnumText.Parse<ReferenceKind>(f.Kind) != ReferenceKind.Quiz)
            .WithErrorCode(CatalogErrors.NotAllowed).WithMessage("Wymagane do ukończenia może być tylko odwołanie do quizu.");
    }

    /// <summary>Klucz powtórzenia: ten sam rodzaj i ten sam identyfikator zewnętrzny; pozycja z błędem rodzaju lub kodu nie ma klucza.</summary>
    public static string? Key(FollowUpItem item)
        => IsFollowUpKind(item.Kind) && ExternalId.TryParse(item.Code, out var id) ? $"{EnumText.Parse<ReferenceKind>(item.Kind)}|{id}" : null;

    private static bool IsFollowUpKind(string? kind)
        => EnumText.TryParse<ReferenceKind>(kind, out var parsed) && ReferenceDefaults.FollowUpKinds.Contains(parsed);
}
