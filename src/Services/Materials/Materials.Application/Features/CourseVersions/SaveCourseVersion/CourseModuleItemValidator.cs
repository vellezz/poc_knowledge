using FluentValidation;
using Materials.Application.Common;
using Materials.Application.Validation;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

/// <summary>
/// Moduł kursu: tytuł wymagany do limitu; materiał lekcji nie powtarza materiału wcześniejszej lekcji kursu — we wcześniejszym
/// module albo wcześniej w tym samym (błąd na <c>modules[i].lessons[j]</c>).
/// </summary>
internal sealed class CourseModuleItemValidator : AbstractValidator<CourseModuleItem>
{
    public CourseModuleItemValidator(IReadOnlyList<CourseModuleItem> modules)
    {
        RuleFor(m => m.Title).RequiredText(CourseVersion.TitleMaxLength);
        RuleForEach(m => m.Lessons).Must((module, lesson, context) => !LessonsBefore(modules, module, context).Contains(lesson))
            .WithErrorCode(CatalogErrors.DuplicateLesson).WithMessage((_, lesson) => $"Materiał {lesson} występuje w kursie więcej niż raz.");
    }

    private static IEnumerable<Guid> LessonsBefore(IReadOnlyList<CourseModuleItem> modules, CourseModuleItem module, ValidationContext<CourseModuleItem> context)
        => modules.TakeWhile(earlier => !ReferenceEquals(earlier, module)).SelectMany(earlier => earlier?.Lessons ?? [])
            .Concat(module.Lessons.Take((int)context.MessageFormatter.PlaceholderValues["CollectionIndex"]));
}
