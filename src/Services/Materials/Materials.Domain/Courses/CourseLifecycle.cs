using Materials.Domain.BuildingBlocks;
using Materials.Domain.Contents;
using Materials.Domain.CourseVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;

namespace Materials.Domain.Courses;

// A course and its versions are separate aggregates saved in one transaction. A step that touches more than one of them
// is coordinated here, so each aggregate changes only itself and raises only its own events.
public static class CourseLifecycle
{
    public static Result Revise(
        Course course, CourseVersion version, EditorialActor actor, CourseRevision revision, MarkupResult body,
        IReadOnlyList<ValidationError> unknownCodes, DateTimeOffset now)
    {
        if (version.Revise(actor, revision, body, unknownCodes).TryGetFailure(out var failure)) return failure;
        course.RecordDraftChange(now);
        return Result.Success();
    }

    public static Result Publish(
        Course course, CourseVersion version, CourseVersion? currentPublication, EditorialActor actor, string? comment, MarkupResult body,
        IReadOnlyList<ValidationError> brokenReferences, IReadOnlySet<ContentId> publishedLessons, DateTimeOffset now)
    {
        if (version.Publish(course, actor, comment, body, brokenReferences, publishedLessons, now).TryGetFailure(out var failure)) return failure;
        currentPublication?.WithdrawAsSuperseded(actor, now);
        course.RecordPublication(now);
        return Result.Success();
    }

    public static Result Delete(Course course, IReadOnlyList<CourseVersion> publishedVersions, EditorialActor actor, DateTimeOffset now)
    {
        if (course.Delete(actor, now).TryGetFailure(out var failure)) return failure;
        foreach (var version in publishedVersions.OrderBy(v => v.Language.Value, StringComparer.Ordinal))
        {
            version.WithdrawWithDeletedSubject(course.Slug, actor, now);
        }

        return Result.Success();
    }
}
