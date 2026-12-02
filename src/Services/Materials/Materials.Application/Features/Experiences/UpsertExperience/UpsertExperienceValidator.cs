using FluentValidation;
using Materials.Application.Validation;
using Materials.Domain.Common;
using Materials.Domain.Experiences;

namespace Materials.Application.Features.Experiences.UpsertExperience;

internal sealed class UpsertExperienceValidator : AbstractValidator<UpsertExperience>
{
    public UpsertExperienceValidator()
    {
        RuleFor(c => c.Code).WellFormedCode("code", DictionaryCode.MaxLength);
        RuleFor(c => c.Input.Name).RequiredText(Experience.NameMaxLength).OverridePropertyName("name");
    }
}
