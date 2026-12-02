using FluentValidation;
using Materials.Application.Validation;
using Materials.Domain.Common;
using Materials.Domain.Languages;

namespace Materials.Application.Features.Dictionaries;

internal sealed class UpsertLanguageValidator : AbstractValidator<UpsertLanguage>
{
    public UpsertLanguageValidator()
    {
        RuleFor(c => c.Code).WellFormedCode("code", LanguageCode.MaxLength);
        RuleFor(c => c.Input.Name).RequiredText(Language.NameMaxLength).OverridePropertyName("name");
        RuleFor(c => c.Input).Custom((input, context) =>
        {
            foreach (var error in Collation.Create(input.Collation).Failure?.Errors ?? [])
            {
                context.AddFailure(ListRules.Failure(error.Field!, error.Code, error.Message));
            }
        });
    }
}
