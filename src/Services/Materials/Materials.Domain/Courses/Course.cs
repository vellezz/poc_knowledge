using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;

namespace Materials.Domain.Courses;

public sealed class Course : AggregateRoot<CourseId>
{
    private Course()
    {
    }

    private Course(CourseId id, Slug slug, DateTimeOffset now)
        : base(id)
    {
        Slug = slug;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Slug Slug { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? LastPublishedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public static Course Create(Slug slug, DateTimeOffset now) => new(CourseId.New(), slug, now);

    public Result<CourseVersion> StartVersion(
        LanguageCode language, VersionLine line, CourseVersion? source, EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (source is not null && source.CourseId != Id) return CourseVersionErrors.UnknownSourceVersion(source.Id.Value);
        if (line.HasOpenVersion) return CourseVersionErrors.OpenVersionExists(language);
        UpdatedAt = now;
        return CourseVersion.StartDraft(Id, language, VersionNo.After(line.HighestVersionNo), source, actor.UserId, now);
    }

    public Result Delete(EditorialActor actor, IReadOnlyList<CourseVersion> publishedVersions, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Delete)) return EditorialVersionErrors.DeleteRequired;
        IsDeleted = true;
        UpdatedAt = now;
        foreach (var version in publishedVersions.OrderBy(v => v.Language.Value, StringComparer.Ordinal))
        {
            version.WithdrawWithDeletedCourse();
            Raise(new VersionStateChanged(SubjectKind.Course, version.Id.Value, VersionState.Published, VersionState.Withdrawn, actor.UserId, WorkflowComments.Deleted, now));
            Raise(new CourseVersionWithdrawn(Id, Slug, version.Id, version.Language, now));
        }

        return Result.Success();
    }

    internal void RecordDraftChange(DateTimeOffset now) => UpdatedAt = now;

    internal void RecordPublication(DateTimeOffset now) => LastPublishedAt = now;
}
