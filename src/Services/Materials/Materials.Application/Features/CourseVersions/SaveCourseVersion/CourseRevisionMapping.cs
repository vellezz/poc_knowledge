using Materials.Application.Editorial;
using Materials.Domain.Contents;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

/// <summary>Komenda zapisu szkicu kursu po walidacji (<see cref="SaveCourseVersionValidator"/>) jako dane szkicu dla domeny.</summary>
internal static class CourseRevisionMapping
{
    public static CourseRevision ToRevision(this SaveCourseVersionCommand command)
        => new(
            command.Title.Trim(), command.Summary, command.DurationSec, command.Level, command.AgeBand, command.ReviewDueAt, command.IsMajorChange,
            DictionaryChecks.WellFormedExperiences(command.Experiences), [.. command.Tags ?? []],
            [.. (command.Modules ?? []).Select(m => new ModulePlan(m.Title.Trim(), [.. (m.Lessons ?? []).Select(ContentId.From)]))]);
}
