using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

internal sealed class SaveCourseVersionValidator : AbstractValidator<SaveCourseVersionCommand>
{
    public SaveCourseVersionValidator()
    {
        RuleFor(c => c.Input.Title).RequiredText(CourseVersion.TitleMaxLength).OverridePropertyName("title");
        RuleFor(c => c.Input.Level).MaxLengthText(CourseVersion.ShortCodeMaxLength).OverridePropertyName("level");
        RuleFor(c => c.Input.AgeBand).MaxLengthText(CourseVersion.ShortCodeMaxLength).OverridePropertyName("ageBand");
        RuleFor(c => c.Input.DurationSec).AtLeast(0).OverridePropertyName("durationSec");
        RuleFor(c => c.Input.Experiences).WithinLimit().OverridePropertyName("experiences");
        RuleForEach(c => c.Input.Experiences).DistinctCode(c => c.Input.Experiences).OverridePropertyName("experiences")
            .When(c => ListRules.IsWithinLimit(c.Input.Experiences));
        RuleFor(c => c.Input.Tags).WithinLimit().OverridePropertyName("tags");
        RuleForEach(c => c.Input.Tags).DistinctCode(c => c.Input.Tags).OverridePropertyName("tags")
            .When(c => ListRules.IsWithinLimit(c.Input.Tags));

        RuleFor(c => c.Input.Modules).Must(modules => (modules?.Count ?? 0) <= CourseVersion.MaxModules)
            .WithErrorCode(CatalogErrors.TooLarge).WithMessage($"Kurs może mieć najwyżej {CourseVersion.MaxModules} modułów.").OverridePropertyName("modules");
        RuleFor(c => c.Input.Modules).Must(modules => LessonCount(modules) <= CourseVersion.MaxLessons)
            .When(c => (c.Input.Modules?.Count ?? 0) <= CourseVersion.MaxModules)
            .WithErrorCode(CatalogErrors.TooLarge).WithMessage($"Kurs może mieć najwyżej {CourseVersion.MaxLessons} lekcji.").OverridePropertyName("lessons");
        RuleForEach(c => c.Input.Modules).SetValidator(c => new CourseModuleItemValidator(c.Input.Modules ?? []))
            .OverridePropertyName("modules")
            .When(c => (c.Input.Modules?.Count ?? 0) <= CourseVersion.MaxModules && LessonCount(c.Input.Modules) <= CourseVersion.MaxLessons);
    }

    private static int LessonCount(IReadOnlyList<CourseModuleItem>? modules) => modules?.Sum(m => m?.Lessons?.Count ?? 0) ?? 0;
}
