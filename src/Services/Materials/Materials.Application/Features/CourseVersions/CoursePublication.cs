using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;

namespace Materials.Application.Features.CourseVersions;

// Publishing is the same whether an editor asks for it or its planned time has come.
internal sealed class CoursePublication(
    ICourseVersionRepository versions, ICourseRepository courses, IContentVersionRepository contentVersions, ReferenceCheck references, IMarkupProcessor markup)
{
    public async Task<Result> PublishAsync(CourseVersion version, EditorialActor editor, string? comment, DateTimeOffset now, CancellationToken ct)
    {
        var course = await courses.GetAsync(version.CourseId, ct);
        if (course is null) return EditorialVersionErrors.NotFound(version.Id.Value);
        var currentPublication = await versions.FindPublishedAsync(version.CourseId, version.Language, ct);
        var body = markup.Process(version.Body.Markdown);
        var brokenReferences = await references.FindUnknownAsync(version, body, ct);
        var publishedLessons = await contentVersions.PublishedInAsync(version.LessonContentIds, version.Language, ct);
        return CourseLifecycle.Publish(course, version, currentPublication, editor, comment, body, brokenReferences, publishedLessons, now);
    }
}
