using FluentValidation;
using FluentValidation.Results;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;

namespace Materials.Application.Features.Versions;

/// <summary>
/// Kształt komendy zapisu szkicu: wymagane pola, zakresy, długości, rodzaje i role, powtórzenia, składnia kodów
/// zewnętrznych, limity list (lista ponad limit jest zgłaszana raz i nie jest sprawdzana pozycja po pozycji). Limity
/// pochodzą z domeny; istnienie kodów, poprawność treści i stan wersji sprawdza przypadek użycia.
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
        RuleFor(c => c.Command).Custom((command, context) =>
        {
            foreach (var error in CompletionErrors(command))
            {
                context.AddFailure(Failure(error.Field!, error.Code, error.Message));
            }
        });
        RuleFor(c => c.Command).Custom((command, context) => ListRules.DistinctCodes(context, "experiences", command.Experiences));
        RuleFor(c => c.Command).Custom((command, context) => ListRules.DistinctCodes(context, "tags", command.Tags));
        RuleFor(c => c.Command).Custom((command, context) => CheckPersons(context, command.Persons));
        RuleFor(c => c.Command).Custom((command, context) => CheckSources(context, command.Sources));
        RuleFor(c => c.Command).Custom((command, context) => CheckFollowUps(context, command.FollowUps));
        RuleFor(c => c.Command).Custom((command, context) => CheckRequiredQuizCodes(context, command.RequiredQuizCodes));
    }

    private static IReadOnlyList<Domain.BuildingBlocks.ValidationError> CompletionErrors(SaveVersionCommand command)
        => CompletionRule.Create(command.CompletionPercent, command.CompletionMinSec).Failure?.Errors ?? [];

    private static bool WithinLimit<T>(ValidationContext<SaveVersion> context, string field, IReadOnlyList<T>? items)
        => ListRules.WithinLimit(context, field, items);

    private static void CheckPersons(ValidationContext<SaveVersion> context, IReadOnlyList<PersonRef>? persons)
    {
        if (persons is null || !WithinLimit(context, "persons", persons)) return;
        var seen = new HashSet<(string, PersonRole)>();
        for (var i = 0; i < persons.Count; i++)
        {
            var person = persons[i];
            var hasCode = !string.IsNullOrWhiteSpace(person?.PersonCode);
            var hasRole = EnumText.TryParse<PersonRole>(person?.Role, out var role);
            if (!hasCode) context.AddFailure(Failure($"persons[{i}].personCode", CatalogErrors.Required, "Kod osoby jest wymagany."));
            if (!hasRole) context.AddFailure(Failure($"persons[{i}].role", CatalogErrors.InvalidValue, "Rola osoby to author albo reviewer."));
            if (hasCode && hasRole && !seen.Add((person!.PersonCode.ToLowerInvariant(), role)))
            {
                context.AddFailure(Failure($"persons[{i}]", CatalogErrors.DuplicateValue, $"Osoba '{person.PersonCode}' w roli {person.Role} występuje więcej niż raz."));
            }
        }
    }

    private static void CheckSources(ValidationContext<SaveVersion> context, IReadOnlyList<SourceItem>? sources)
    {
        if (sources is null || !WithinLimit(context, "sources", sources)) return;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < sources.Count; i++)
        {
            var source = sources[i];
            var problems = new List<ValidationFailure>();
            AddTextProblems(problems, $"sources[{i}].code", source?.Code, required: true, ContentVersion.SourceCodeMaxLength);
            AddTextProblems(problems, $"sources[{i}].text", source?.Text, required: true, maxLength: null);
            AddTextProblems(problems, $"sources[{i}].url", source?.Url, required: false, ContentVersion.UrlMaxLength);
            AddTextProblems(problems, $"sources[{i}].doi", source?.Doi, required: false, ContentVersion.DoiMaxLength);
            problems.ForEach(context.AddFailure);
            if (problems.Count == 0 && !seen.Add(source!.Code))
            {
                context.AddFailure(Failure($"sources[{i}].code", CatalogErrors.DuplicateValue, $"Źródło '{source.Code}' występuje więcej niż raz."));
            }
        }
    }

    private static void CheckFollowUps(ValidationContext<SaveVersion> context, IReadOnlyList<FollowUpItem>? items)
    {
        if (items is null || !WithinLimit(context, "followUps", items)) return;
        var seen = new HashSet<(ReferenceKind, Guid)>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var field = $"followUps[{i}]";
            var problems = new List<ValidationFailure>();
            var kindOk = EnumText.TryParse<ReferenceKind>(item?.Kind, out var kind) && ReferenceDefaults.FollowUpKinds.Contains(kind);
            if (!kindOk) problems.Add(Failure($"{field}.kind", CatalogErrors.InvalidValue, "Rodzaj to quiz, exercise, test albo tool."));
            if (!ExternalId.TryParse(item?.Code, out var externalId)) problems.Add(InvalidExternalCode($"{field}.code", item?.Code));
            AddTextProblems(problems, $"{field}.label", item?.Label, required: false, ContentVersion.LabelMaxLength);
            if (item?.Role is not null && !EnumText.TryParse<ReferenceRole>(item.Role, out _))
            {
                problems.Add(Failure($"{field}.role", CatalogErrors.InvalidValue, "Rola to checks albo suggests."));
            }

            if (item?.RequiredForCompletion == true && kindOk && kind != ReferenceKind.Quiz)
            {
                problems.Add(Failure($"{field}.requiredForCompletion", CatalogErrors.NotAllowed, "Wymagane do ukończenia może być tylko odwołanie do quizu."));
            }

            problems.ForEach(context.AddFailure);
            if (problems.Count == 0 && !seen.Add((kind, externalId)))
            {
                context.AddFailure(Failure(field, CatalogErrors.DuplicateValue, $"Pozycja {item!.Kind} '{item.Code}' występuje więcej niż raz."));
            }
        }
    }

    private static void CheckRequiredQuizCodes(ValidationContext<SaveVersion> context, IReadOnlyList<string>? codes)
    {
        if (codes is null || !WithinLimit(context, "requiredQuizCodes", codes)) return;
        for (var i = 0; i < codes.Count; i++)
        {
            if (!ExternalId.TryParse(codes[i], out _)) context.AddFailure(InvalidExternalCode($"requiredQuizCodes[{i}]", codes[i]));
        }
    }

    private static void AddTextProblems(List<ValidationFailure> problems, string field, string? value, bool required, int? maxLength)
    {
        if (required && string.IsNullOrWhiteSpace(value)) problems.Add(Failure(field, CatalogErrors.Required, "Pole jest wymagane."));
        else if (value is not null && maxLength is { } max && value.Length > max) problems.Add(Failure(field, CatalogErrors.TooLong, $"Pole może mieć najwyżej {max} znaków."));
    }

    private static ValidationFailure InvalidExternalCode(string field, string? value)
        => Failure(field, CatalogErrors.InvalidCode, $"Kod '{value}' nie jest identyfikatorem base62 ({ExternalId.Length} znaki).");

    private static ValidationFailure Failure(string field, string code, string message) => ListRules.Failure(field, code, message);
}
