using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.Courses;

/// <summary>
/// Kształt komendy zapisu szkicu kursu: pola opisu, experience i tagi bez powtórzeń, limity modułów i lekcji, tytuły
/// modułów, materiał najwyżej raz w kursie. Istnienie kodów i materiałów sprawdza przypadek użycia.
/// </summary>
internal sealed class SaveCourseVersionValidator : AbstractValidator<SaveCourseVersion>
{
    public SaveCourseVersionValidator()
    {
        RuleFor(c => c.Command.Title).RequiredText(CourseVersion.TitleMaxLength).OverridePropertyName("title");
        RuleFor(c => c.Command.Level).MaxLengthText(CourseVersion.ShortCodeMaxLength).OverridePropertyName("level");
        RuleFor(c => c.Command.AgeBand).MaxLengthText(CourseVersion.ShortCodeMaxLength).OverridePropertyName("ageBand");
        RuleFor(c => c.Command.DurationSec).AtLeast(0).OverridePropertyName("durationSec");
        RuleFor(c => c.Command).Custom((command, context) => ListRules.DistinctCodes(context, "experiences", command.Experiences));
        RuleFor(c => c.Command).Custom((command, context) => ListRules.DistinctCodes(context, "tags", command.Tags));
        RuleFor(c => c.Command).Custom((command, context) => CheckModules(context, command.Modules ?? []));
    }

    private static void CheckModules(ValidationContext<SaveCourseVersion> context, IReadOnlyList<CourseModuleItem> modules)
    {
        if (modules.Count > CourseVersion.MaxModules)
        {
            context.AddFailure(ListRules.Failure("modules", CatalogErrors.TooLarge, $"Kurs może mieć najwyżej {CourseVersion.MaxModules} modułów."));
            return;
        }

        if (modules.Sum(m => m?.Lessons?.Count ?? 0) > CourseVersion.MaxLessons)
        {
            context.AddFailure(ListRules.Failure("lessons", CatalogErrors.TooLarge, $"Kurs może mieć najwyżej {CourseVersion.MaxLessons} lekcji."));
            return;
        }

        var seen = new HashSet<Guid>();
        for (var i = 0; i < modules.Count; i++)
        {
            var title = modules[i]?.Title;
            if (string.IsNullOrWhiteSpace(title)) context.AddFailure(ListRules.Failure($"modules[{i}].title", CatalogErrors.Required, "Pole jest wymagane."));
            else if (title.Length > CourseVersion.TitleMaxLength) context.AddFailure(ListRules.Failure($"modules[{i}].title", CatalogErrors.TooLong, $"Pole może mieć najwyżej {CourseVersion.TitleMaxLength} znaków."));
            var lessons = modules[i]?.Lessons ?? [];
            for (var j = 0; j < lessons.Count; j++)
            {
                if (!seen.Add(lessons[j]))
                {
                    context.AddFailure(ListRules.Failure($"modules[{i}].lessons[{j}]", CatalogErrors.DuplicateLesson, $"Materiał {lessons[j]} występuje w kursie więcej niż raz."));
                }
            }
        }
    }
}
