using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Courses;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>
/// Walidacja pól komendy zapisu kursu bez bazy: tytuły, długości, limity (50 modułów, 200 lekcji w sumie) i powtórzenia
/// (ten sam materiał dwa razy w kursie). Zwraca dane szkicu: teksty obcięte z brzegów, listy bez błędnych i powtórzonych
/// pozycji. Istnienie materiałów, experience i tagów sprawdza handler zapisu. Limity pochodzą z domeny.
/// </summary>
internal static class CourseCommandValidator
{
    public static CourseRevision Validate(SaveCourseVersionCommand cmd, List<ValidationError> errors)
    {
        FieldRules.RequiredText(errors, "title", cmd.Title, CourseVersion.TitleMaxLength);
        FieldRules.MaxLength(errors, "level", cmd.Level, CourseVersion.ShortCodeMaxLength);
        FieldRules.MaxLength(errors, "ageBand", cmd.AgeBand, CourseVersion.ShortCodeMaxLength);
        FieldRules.Range(errors, "durationSec", cmd.DurationSec, 0);

        var experiences = VersionCommandValidator.DistinctCodes(errors, "experiences", VersionCommandValidator.Capped(errors, "experiences", cmd.Experiences));
        var tags = VersionCommandValidator.DistinctCodes(errors, "tags", VersionCommandValidator.Capped(errors, "tags", cmd.Tags));
        var modules = Modules(errors, cmd.Modules ?? []);

        return new CourseRevision(
            cmd.Title?.Trim() ?? string.Empty, cmd.Summary, cmd.DurationSec, cmd.Level, cmd.AgeBand, cmd.ReviewDueAt, cmd.IsMajorChange,
            experiences, tags, modules);
    }

    private static List<ModulePlan> Modules(List<ValidationError> errors, IReadOnlyList<CourseModuleItem> modules)
    {
        if (modules.Count > CourseVersion.MaxModules)
        {
            errors.Add(ValidationError.ForField("modules", CatalogErrors.TooLarge, $"Kurs może mieć najwyżej {CourseVersion.MaxModules} modułów."));
            return [];
        }

        if (modules.Sum(m => m?.Lessons?.Count ?? 0) > CourseVersion.MaxLessons)
        {
            errors.Add(ValidationError.ForField("lessons", CatalogErrors.TooLarge, $"Kurs może mieć najwyżej {CourseVersion.MaxLessons} lekcji."));
            return [];
        }

        var seen = new HashSet<Guid>();
        var result = new List<ModulePlan>();
        for (var i = 0; i < modules.Count; i++)
        {
            var module = modules[i];
            FieldRules.RequiredText(errors, $"modules[{i}].title", module?.Title, CourseVersion.TitleMaxLength);

            var lessons = new List<ContentId>();
            var items = module?.Lessons ?? [];
            for (var j = 0; j < items.Count; j++)
            {
                if (seen.Add(items[j]))
                {
                    lessons.Add(ContentId.From(items[j]));
                }
                else
                {
                    errors.Add(ValidationError.ForField($"modules[{i}].lessons[{j}]", CatalogErrors.DuplicateLesson,
                        $"Materiał {items[j]} występuje w kursie więcej niż raz."));
                }
            }

            result.Add(new ModulePlan(module?.Title?.Trim() ?? string.Empty, lessons));
        }

        return result;
    }
}
