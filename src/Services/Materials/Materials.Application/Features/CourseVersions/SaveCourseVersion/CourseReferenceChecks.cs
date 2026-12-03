using Materials.Application.Common;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

internal sealed class CourseReferenceChecks(IReferenceDirectory directory)
{
    public async Task<IReadOnlyList<ValidationError>> FindUnknownAsync(LanguageCode language, SaveCourseVersionInput command, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        await DictionaryChecks.ExperiencesAndTagsAsync(directory, language, command.Experiences, command.Tags, errors, ct);
        var modules = command.Modules ?? [];
        var ids = modules.Where(m => m?.Lessons is not null).SelectMany(m => m.Lessons).Distinct().Select(ContentId.From).ToList();
        var existing = ids.Count == 0 ? new HashSet<ContentId>() : await directory.ExistingContentsAsync(ids, ct);
        for (var i = 0; i < modules.Count; i++)
        {
            var lessons = modules[i]?.Lessons ?? [];
            for (var j = 0; j < lessons.Count; j++)
            {
                if (!existing.Contains(ContentId.From(lessons[j])))
                {
                    errors.Add(ValidationError.ForField($"modules[{i}].lessons[{j}]", CatalogErrors.UnknownContent, $"Materiał {lessons[j]} nie istnieje."));
                }
            }
        }

        return errors;
    }
}
