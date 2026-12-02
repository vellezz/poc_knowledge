using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.Codes;
using Materials.Domain.Languages;

namespace Materials.Application.Features.Languages.UpsertLanguage;

internal sealed class UpsertLanguageValidator : AbstractValidator<UpsertLanguageCommand>
{
    public UpsertLanguageValidator()
    {
        RuleFor(c => c.Code).WellFormedCode("code", LanguageCode.MaxLength);
        RuleFor(c => c.Input.Name).RequiredText(Language.NameMaxLength).OverridePropertyName("name");
        RuleFor(c => c.Input.Collation).Must(Collation.IsWellFormed)
            .WithErrorCode(CatalogErrors.InvalidValue).WithMessage(Collation.FormatRule).OverridePropertyName("collation");
    }
}
