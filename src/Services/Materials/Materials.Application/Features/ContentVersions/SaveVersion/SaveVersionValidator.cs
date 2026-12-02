using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

/// <summary>
/// Kształt komendy zapisu szkicu: wymagane pola, zakresy, długości, rodzaje i role, powtórzenia, składnia kodów
/// zewnętrznych, limity list. Limity pochodzą z domeny; istnienie kodów, poprawność treści i stan wersji sprawdza przypadek
/// użycia.
/// </summary>
internal sealed class SaveVersionValidator : AbstractValidator<SaveVersion>
{
    public SaveVersionValidator()
    {
        RuleFor(c => c.Command.Title).RequiredText(ContentVersion.TitleMaxLength).OverridePropertyName("title");
        RuleFor(c => c.Command.Level).MaxLengthText(ContentVersion.ShortCodeMaxLength).OverridePropertyName("level");
        RuleFor(c => c.Command.AgeBand).MaxLengthText(ContentVersion.ShortCodeMaxLength).OverridePropertyName("ageBand");
        RuleFor(c => c.Command.MinAppVersion).MaxLengthText(ContentVersion.MinAppVersionMaxLength).OverridePropertyName("minAppVersion");
        RuleFor(c => c.Command.DurationSec).AtLeast(0).OverridePropertyName("durationSec");
        RuleFor(c => c.Command.OfflineSizeBytes).AtLeast(0).OverridePropertyName("offlineSizeBytes");
        RuleFor(c => c.Command.CompletionPercent).Must(CompletionRule.IsValidPercent).WithErrorCode(CatalogErrors.OutOfRange)
            .WithMessage($"Wartość musi być od {CompletionRule.MinPercent} do {CompletionRule.MaxPercent}.").OverridePropertyName("completionPercent");
        RuleFor(c => c.Command.CompletionMinSec).Must(CompletionRule.IsValidMinSec).WithErrorCode(CatalogErrors.OutOfRange)
            .WithMessage($"Wartość musi być co najmniej {CompletionRule.MinSeconds}.").OverridePropertyName("completionMinSec");

        RuleFor(c => c.Command.Experiences).WithinLimit().OverridePropertyName("experiences");
        RuleForEach(c => c.Command.Experiences).DistinctCode(c => c.Command.Experiences).OverridePropertyName("experiences")
            .When(c => ListRules.IsWithinLimit(c.Command.Experiences));
        RuleFor(c => c.Command.Tags).WithinLimit().OverridePropertyName("tags");
        RuleForEach(c => c.Command.Tags).DistinctCode(c => c.Command.Tags).OverridePropertyName("tags")
            .When(c => ListRules.IsWithinLimit(c.Command.Tags));

        RuleFor(c => c.Command.Persons).WithinLimit().OverridePropertyName("persons");
        RuleForEach(c => c.Command.Persons).SetValidator(new PersonRefValidator()).OverridePropertyName("persons")
            .When(c => ListRules.IsWithinLimit(c.Command.Persons));
        RuleForEach(c => c.Command.Persons)
            .NotRepeatedEarlier(c => c.Command.Persons, PersonRefValidator.Key)
            .WithMessage((_, person) => $"Osoba '{person.PersonCode}' w roli {person.Role} występuje więcej niż raz.")
            .OverridePropertyName("persons").When(c => ListRules.IsWithinLimit(c.Command.Persons));

        RuleFor(c => c.Command.Sources).WithinLimit().OverridePropertyName("sources");
        RuleForEach(c => c.Command.Sources).SetValidator(c => new SourceItemValidator(c.Command.Sources ?? [])).OverridePropertyName("sources")
            .When(c => ListRules.IsWithinLimit(c.Command.Sources));

        RuleFor(c => c.Command.FollowUps).WithinLimit().OverridePropertyName("followUps");
        RuleForEach(c => c.Command.FollowUps).SetValidator(new FollowUpItemValidator()).OverridePropertyName("followUps")
            .When(c => ListRules.IsWithinLimit(c.Command.FollowUps));
        RuleForEach(c => c.Command.FollowUps)
            .NotRepeatedEarlier(c => c.Command.FollowUps, FollowUpItemValidator.Key)
            .WithMessage((_, item) => $"Pozycja {item.Kind} '{item.Code}' występuje więcej niż raz.")
            .OverridePropertyName("followUps").When(c => ListRules.IsWithinLimit(c.Command.FollowUps));

        RuleFor(c => c.Command.RequiredQuizCodes).WithinLimit().OverridePropertyName("requiredQuizCodes");
        RuleForEach(c => c.Command.RequiredQuizCodes).ExternalCode().OverridePropertyName("requiredQuizCodes")
            .When(c => ListRules.IsWithinLimit(c.Command.RequiredQuizCodes));
    }
}
