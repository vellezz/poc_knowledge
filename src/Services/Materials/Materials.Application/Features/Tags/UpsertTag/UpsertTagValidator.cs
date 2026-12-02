using FluentValidation;
using Materials.Application.Validation;
using Materials.Domain.Common;
using Materials.Domain.Tags;

namespace Materials.Application.Features.Tags.UpsertTag;

internal sealed class UpsertTagValidator : AbstractValidator<UpsertTag>
{
    public UpsertTagValidator()
    {
        RuleFor(c => c.Code).WellFormedCode("code", DictionaryCode.MaxLength);
        RuleFor(c => c.Input.Name).RequiredText(Tag.NameMaxLength).OverridePropertyName("name");
    }
}
