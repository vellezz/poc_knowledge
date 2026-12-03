using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.CourseVersions;

public sealed record ModulePlan(string Title, IReadOnlyList<ContentId> Lessons)
{
    internal static (IReadOnlyList<ModulePlan> Modules, IReadOnlyList<ValidationError> Errors) ParseList(IReadOnlyList<ModuleInput>? inputs)
    {
        inputs ??= [];
        if (inputs.Count > CourseVersion.MaxModules)
        {
            return ([], [ValidationError.ForField("modules", CatalogErrorCodes.TooLarge, $"Kurs może mieć najwyżej {CourseVersion.MaxModules} modułów.")]);
        }

        if (inputs.Sum(m => m.Lessons.Count) > CourseVersion.MaxLessons)
        {
            return ([], [ValidationError.ForField("lessons", CatalogErrorCodes.TooLarge, $"Kurs może mieć najwyżej {CourseVersion.MaxLessons} lekcji.")]);
        }

        var seen = new HashSet<Guid>();
        List<ValidationError> errors =
        [
            .. inputs.SelectMany((module, i) => FieldRules.Required($"modules[{i}].title", module.Title, CourseVersion.TitleMaxLength)
                .Concat(module.Lessons.Select((lesson, j) => (lesson, j)).Where(x => !seen.Add(x.lesson))
                    .Select(x => ValidationError.ForField(
                        $"modules[{i}].lessons[{x.j}]", CatalogErrorCodes.DuplicateLesson, $"Materiał {x.lesson} występuje w kursie więcej niż raz.")))),
        ];
        if (errors.Count > 0) return ([], errors);
        return ([.. inputs.Select(m => new ModulePlan(m.Title!.Trim(), [.. m.Lessons.Select(ContentId.From)]))], errors);
    }
}
