using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Versions;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Courses;

/// <summary>Komenda zapisu kursu po walidacji pól: teksty obcięte z brzegów, listy bez błędnych i powtórzonych pozycji.</summary>
internal sealed record CourseData(
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand, DateOnly? ReviewDueAt, bool IsMajorChange,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, IReadOnlyList<CourseModuleItem> Modules);

/// <summary>
/// Walidacja pól komendy zapisu kursu bez bazy: tytuły, długości, limity (50 modułów, 200 lekcji w sumie) i powtórzenia
/// (ten sam materiał dwa razy w kursie). Istnienie materiałów, experience i tagów sprawdza serwis.
/// </summary>
internal static class CourseCommandValidator
{
    public const int MaxModules = 50;
    public const int MaxLessons = 200;

    public static CourseData Validate(SaveCourseVersionCommand cmd, List<ValidationError> errors)
    {
        FieldRules.RequiredText(errors, "title", cmd.Title, VersionCommandValidator.TitleMaxLength);
        FieldRules.MaxLength(errors, "level", cmd.Level, VersionCommandValidator.ShortCodeMaxLength);
        FieldRules.MaxLength(errors, "ageBand", cmd.AgeBand, VersionCommandValidator.ShortCodeMaxLength);
        FieldRules.Range(errors, "durationSec", cmd.DurationSec, 0);

        var experiences = VersionCommandValidator.DistinctCodes(errors, "experiences", VersionCommandValidator.Capped(errors, "experiences", cmd.Experiences));
        var tags = VersionCommandValidator.DistinctCodes(errors, "tags", VersionCommandValidator.Capped(errors, "tags", cmd.Tags));
        var modules = Modules(errors, cmd.Modules ?? []);

        return new CourseData(
            cmd.Title?.Trim() ?? string.Empty, cmd.Summary, cmd.DurationSec, cmd.Level, cmd.AgeBand, cmd.ReviewDueAt, cmd.IsMajorChange,
            experiences, tags, modules);
    }

    private static List<CourseModuleItem> Modules(List<ValidationError> errors, IReadOnlyList<CourseModuleItem> modules)
    {
        if (modules.Count > MaxModules)
        {
            errors.Add(ValidationError.ForField("modules", CatalogErrors.TooLarge, $"Kurs może mieć najwyżej {MaxModules} modułów."));
            return [];
        }

        if (modules.Sum(m => m?.Lessons?.Count ?? 0) > MaxLessons)
        {
            errors.Add(ValidationError.ForField("lessons", CatalogErrors.TooLarge, $"Kurs może mieć najwyżej {MaxLessons} lekcji."));
            return [];
        }

        var seen = new HashSet<Guid>();
        var result = new List<CourseModuleItem>();
        for (var i = 0; i < modules.Count; i++)
        {
            var module = modules[i];
            FieldRules.RequiredText(errors, $"modules[{i}].title", module?.Title, VersionCommandValidator.TitleMaxLength);

            var lessons = new List<Guid>();
            var items = module?.Lessons ?? [];
            for (var j = 0; j < items.Count; j++)
            {
                if (seen.Add(items[j]))
                {
                    lessons.Add(items[j]);
                }
                else
                {
                    errors.Add(ValidationError.ForField($"modules[{i}].lessons[{j}]", CatalogErrors.DuplicateLesson,
                        $"Materiał {items[j]} występuje w kursie więcej niż raz."));
                }
            }

            result.Add(new CourseModuleItem(module?.Title?.Trim() ?? string.Empty, lessons));
        }

        return result;
    }
}
