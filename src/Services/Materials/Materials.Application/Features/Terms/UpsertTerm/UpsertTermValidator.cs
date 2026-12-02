using FluentValidation;
using Materials.Application.Validation;
using Materials.Domain.Common;
using Materials.Domain.Terms;

namespace Materials.Application.Features.Terms.UpsertTerm;

internal sealed class UpsertTermValidator : AbstractValidator<UpsertTerm>
{
    public UpsertTermValidator()
    {
        RuleFor(c => c.Code).WellFormedCode("code", DictionaryCode.MaxLength);
        RuleFor(c => c.Input.Name).RequiredText(Term.NameMaxLength).OverridePropertyName("name");
        RuleFor(c => c.Input.Definition).RequiredText().OverridePropertyName("definition");
    }
}
