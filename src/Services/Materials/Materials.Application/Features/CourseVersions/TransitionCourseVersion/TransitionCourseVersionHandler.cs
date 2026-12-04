using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

internal sealed class TransitionCourseVersionHandler(
    ICourseVersionRepository versions, ICourseRepository courses, IContentVersionRepository contentVersions,
    ReferenceCheck references, IMarkupProcessor markup, ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : TransitionHandler<TransitionCourseVersionCommand, CourseVersion, CourseVersionId>(user, clock, unitOfWork)
{
    protected override Task<CourseVersion?> FindVersionAsync(CourseVersionId versionId, CancellationToken ct) => versions.GetAsync(versionId, ct);

    protected override async Task<Result> PublishAsync(
        CourseVersion version, EditorialActor editor, string? comment, DateTimeOffset now, CancellationToken ct)
    {
        var course = await courses.GetAsync(version.CourseId, ct);
        if (course is null) return EditorialVersionErrors.NotFound(version.Id.Value);
        var currentPublication = await versions.FindPublishedAsync(version.CourseId, version.Language, ct);
        var body = markup.Process(version.Body.Markdown);
        var brokenReferences = await references.FindUnknownAsync(version, body, ct);
        var publishedLessons = await contentVersions.PublishedInAsync(version.LessonContentIds, version.Language, ct);
        return CourseLifecycle.Publish(course, version, currentPublication, editor, comment, body, brokenReferences, publishedLessons, now);
    }

    protected override async Task<Result> WithdrawAsync(
        CourseVersion version, EditorialActor editor, string? comment, DateTimeOffset now, CancellationToken ct)
    {
        var course = await courses.GetAsync(version.CourseId, ct);
        if (course is null) return EditorialVersionErrors.NotFound(version.Id.Value);
        return version.Withdraw(course.Slug, editor, comment, now);
    }
}
