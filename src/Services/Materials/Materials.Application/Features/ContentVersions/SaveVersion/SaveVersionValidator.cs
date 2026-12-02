using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

internal sealed class SaveVersionValidator : AbstractValidator<SaveVersionCommand>
{
    public SaveVersionValidator()
    {
        RuleFor(c => c.Input.Title).RequiredText(ContentVersion.TitleMaxLength).OverridePropertyName("title");
        RuleFor(c => c.Input.Level).MaxLengthText(ContentVersion.ShortCodeMaxLength).OverridePropertyName("level");
        RuleFor(c => c.Input.AgeBand).MaxLengthText(ContentVersion.ShortCodeMaxLength).OverridePropertyName("ageBand");
        RuleFor(c => c.Input.MinAppVersion).MaxLengthText(ContentVersion.MinAppVersionMaxLength).OverridePropertyName("minAppVersion");
        RuleFor(c => c.Input.DurationSec).AtLeast(0).OverridePropertyName("durationSec");
        RuleFor(c => c.Input.OfflineSizeBytes).AtLeast(0).OverridePropertyName("offlineSizeBytes");
        RuleFor(c => c.Input.CompletionPercent).Must(CompletionRule.IsValidPercent).WithErrorCode(CatalogErrors.OutOfRange)
            .WithMessage($"Wartość musi być od {CompletionRule.MinPercent} do {CompletionRule.MaxPercent}.").OverridePropertyName("completionPercent");
        RuleFor(c => c.Input.CompletionMinSec).Must(CompletionRule.IsValidMinSec).WithErrorCode(CatalogErrors.OutOfRange)
            .WithMessage($"Wartość musi być co najmniej {CompletionRule.MinSeconds}.").OverridePropertyName("completionMinSec");

        RuleFor(c => c.Input.Experiences).WithinLimit().OverridePropertyName("experiences");
        RuleForEach(c => c.Input.Experiences).DistinctCode(c => c.Input.Experiences).OverridePropertyName("experiences")
            .When(c => ListRules.IsWithinLimit(c.Input.Experiences));
        RuleFor(c => c.Input.Tags).WithinLimit().OverridePropertyName("tags");
        RuleForEach(c => c.Input.Tags).DistinctCode(c => c.Input.Tags).OverridePropertyName("tags")
            .When(c => ListRules.IsWithinLimit(c.Input.Tags));

        RuleFor(c => c.Input.Persons).WithinLimit().OverridePropertyName("persons");
        RuleForEach(c => c.Input.Persons).SetValidator(new PersonRefValidator()).OverridePropertyName("persons")
            .When(c => ListRules.IsWithinLimit(c.Input.Persons));
        RuleForEach(c => c.Input.Persons)
            .NotRepeatedEarlier(c => c.Input.Persons, PersonRefValidator.Key)
            .WithMessage((_, person) => $"Osoba '{person.PersonCode}' w roli {person.Role} występuje więcej niż raz.")
            .OverridePropertyName("persons").When(c => ListRules.IsWithinLimit(c.Input.Persons));

        RuleFor(c => c.Input.Sources).WithinLimit().OverridePropertyName("sources");
        RuleForEach(c => c.Input.Sources).SetValidator(c => new SourceItemValidator(c.Input.Sources ?? [])).OverridePropertyName("sources")
            .When(c => ListRules.IsWithinLimit(c.Input.Sources));

        RuleFor(c => c.Input.FollowUps).WithinLimit().OverridePropertyName("followUps");
        RuleForEach(c => c.Input.FollowUps).SetValidator(new FollowUpItemValidator()).OverridePropertyName("followUps")
            .When(c => ListRules.IsWithinLimit(c.Input.FollowUps));
        RuleForEach(c => c.Input.FollowUps)
            .NotRepeatedEarlier(c => c.Input.FollowUps, FollowUpItemValidator.Key)
            .WithMessage((_, item) => $"Pozycja {item.Kind} '{item.Code}' występuje więcej niż raz.")
            .OverridePropertyName("followUps").When(c => ListRules.IsWithinLimit(c.Input.FollowUps));

        RuleFor(c => c.Input.RequiredQuizCodes).WithinLimit().OverridePropertyName("requiredQuizCodes");
        RuleForEach(c => c.Input.RequiredQuizCodes).ExternalCode().OverridePropertyName("requiredQuizCodes")
            .When(c => ListRules.IsWithinLimit(c.Input.RequiredQuizCodes));
    }
}
