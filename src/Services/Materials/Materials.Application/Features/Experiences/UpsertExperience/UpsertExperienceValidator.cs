using FluentValidation;
using Materials.Application.Validation;
using Materials.Domain.Codes;
using Materials.Domain.Experiences;

namespace Materials.Application.Features.Experiences.UpsertExperience;

internal sealed class UpsertExperienceValidator : AbstractValidator<UpsertExperienceCommand>
{
    public UpsertExperienceValidator()
    {
        RuleFor(c => c.Code).WellFormedCode("code", ExperienceCode.MaxLength);
        RuleFor(c => c.Input.Name).RequiredText(Experience.NameMaxLength).OverridePropertyName("name");
    }
}
