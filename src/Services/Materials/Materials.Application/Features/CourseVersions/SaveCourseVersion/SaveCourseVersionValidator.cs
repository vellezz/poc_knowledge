using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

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
        RuleFor(c => c.Command.Experiences).WithinLimit().OverridePropertyName("experiences");
        RuleForEach(c => c.Command.Experiences).DistinctCode(c => c.Command.Experiences).OverridePropertyName("experiences")
            .When(c => ListRules.IsWithinLimit(c.Command.Experiences));
        RuleFor(c => c.Command.Tags).WithinLimit().OverridePropertyName("tags");
        RuleForEach(c => c.Command.Tags).DistinctCode(c => c.Command.Tags).OverridePropertyName("tags")
            .When(c => ListRules.IsWithinLimit(c.Command.Tags));

        RuleFor(c => c.Command.Modules).Must(modules => (modules?.Count ?? 0) <= CourseVersion.MaxModules)
            .WithErrorCode(CatalogErrors.TooLarge).WithMessage($"Kurs może mieć najwyżej {CourseVersion.MaxModules} modułów.").OverridePropertyName("modules");
        RuleFor(c => c.Command.Modules).Must(modules => LessonCount(modules) <= CourseVersion.MaxLessons)
            .When(c => (c.Command.Modules?.Count ?? 0) <= CourseVersion.MaxModules)
            .WithErrorCode(CatalogErrors.TooLarge).WithMessage($"Kurs może mieć najwyżej {CourseVersion.MaxLessons} lekcji.").OverridePropertyName("lessons");
        RuleForEach(c => c.Command.Modules).SetValidator(c => new CourseModuleItemValidator(c.Command.Modules ?? []))
            .OverridePropertyName("modules")
            .When(c => (c.Command.Modules?.Count ?? 0) <= CourseVersion.MaxModules && LessonCount(c.Command.Modules) <= CourseVersion.MaxLessons);
    }

    private static int LessonCount(IReadOnlyList<CourseModuleItem>? modules) => modules?.Sum(m => m?.Lessons?.Count ?? 0) ?? 0;
}
