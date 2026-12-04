using Materials.Domain.BuildingBlocks;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

internal static class CourseRevisionMapping
{
    public static Result<CourseRevision> ToRevision(this SaveCourseVersionInput input)
        => CourseRevision.Create(new CourseRevisionInput(
            input.Title, input.Summary, input.DurationSec, input.Level, input.AgeBand, input.ReviewDueAt, input.IsMajorChange,
            input.Experiences, input.Tags,
            input.Modules?.Select(m => new ModuleInput(m?.Title, m?.Lessons ?? [])).ToList()));
}
