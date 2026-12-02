using FluentValidation;
using Materials.Application.Validation;
using Materials.Domain.Codes;
using Materials.Domain.Tags;

namespace Materials.Application.Features.Tags.UpsertTag;

internal sealed class UpsertTagValidator : AbstractValidator<UpsertTagCommand>
{
    public UpsertTagValidator()
    {
        RuleFor(c => c.Code).WellFormedCode("code", DictionaryCode.MaxLength);
        RuleFor(c => c.Input.Name).RequiredText(Tag.NameMaxLength).OverridePropertyName("name");
    }
}
