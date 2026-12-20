using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Workflow;

namespace Materials.Domain.Courses;

public sealed class Course : AggregateRoot<CourseId>
{
    private Course()
    {
    }

    private Course(CourseId id, DateTimeOffset now)
        : base(id)
    {
        CreatedAt = now;
        UpdatedAt = now;
    }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? LastPublishedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public static Course Create(DateTimeOffset now) => new(CourseId.New(), now);

    public Result<CourseVersion> StartVersion(
        LanguageCode language, VersionLine line, CourseVersion? source, EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (source is not null && source.CourseId != Id) return CourseVersionErrors.UnknownSourceVersion(source.Id.Value);
        if (line.HasOpenVersion) return CourseVersionErrors.OpenVersionExists(language);
        UpdatedAt = now;
        return CourseVersion.StartDraft(Id, language, VersionNo.After(line.HighestVersionNo), source, actor.UserId, now);
    }

    public Result<CourseDuplicate> Duplicate(CourseVersion original, EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (original.CourseId != Id) return CourseVersionErrors.UnknownSourceVersion(original.Id.Value);
        var copy = Create(now);
        return new CourseDuplicate(copy, CourseVersion.StartCopy(copy.Id, original, actor.UserId, now));
    }

    public Result Restore(EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Delete)) return EditorialVersionErrors.DeleteRequired;
        IsDeleted = false;
        UpdatedAt = now;
        return Result.Success();
    }

    internal Result Delete(EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Delete)) return EditorialVersionErrors.DeleteRequired;
        IsDeleted = true;
        UpdatedAt = now;
        return Result.Success();
    }

    internal void RecordDraftChange(DateTimeOffset now) => UpdatedAt = now;

    internal void RecordPublication(DateTimeOffset now) => LastPublishedAt = now;
}
