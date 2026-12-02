using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

/// <summary>
/// Pozycja bibliografii: kod i tekst wymagane, limity długości; kod poprawnej pozycji nie powtarza kodu wcześniejszej
/// poprawnej pozycji tej samej listy (błąd na <c>sources[i].code</c>).
/// </summary>
internal sealed class SourceItemValidator : AbstractValidator<SourceItem>
{
    public SourceItemValidator(IReadOnlyList<SourceItem> sources)
    {
        RuleFor(s => s.Code).RequiredText(ContentVersion.SourceCodeMaxLength);
        RuleFor(s => s.Text).RequiredText();
        RuleFor(s => s.Url).MaxLengthText(ContentVersion.UrlMaxLength);
        RuleFor(s => s.Doi).MaxLengthText(ContentVersion.DoiMaxLength);
        RuleFor(s => s.Code).Must((source, _) => !IsRepeated(sources, source))
            .WithErrorCode(CatalogErrors.DuplicateValue).WithMessage((_, code) => $"Źródło '{code}' występuje więcej niż raz.");
    }

    private static bool IsRepeated(IReadOnlyList<SourceItem> sources, SourceItem source)
        => IsWellFormed(source)
           && sources.TakeWhile(earlier => !ReferenceEquals(earlier, source))
               .Any(earlier => IsWellFormed(earlier) && string.Equals(earlier.Code, source.Code, StringComparison.OrdinalIgnoreCase));

    private static bool IsWellFormed(SourceItem source)
        => !string.IsNullOrWhiteSpace(source.Code) && source.Code.Length <= ContentVersion.SourceCodeMaxLength
           && !string.IsNullOrWhiteSpace(source.Text)
           && (source.Url?.Length ?? 0) <= ContentVersion.UrlMaxLength && (source.Doi?.Length ?? 0) <= ContentVersion.DoiMaxLength;
}
