using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;

namespace Materials.Domain.Contents;

public sealed class Content : AggregateRoot<ContentId>
{
    private Content()
    {
    }

    private Content(ContentId id, ContentType type, DateTimeOffset now)
        : base(id)
    {
        Type = type;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public ContentType Type { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? LastPublishedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public static Content Create(ContentType type, DateTimeOffset now) => new(ContentId.New(), type, now);

    public Result<ContentVersion> StartVersion(
        LanguageCode language, VersionLine line, ContentVersion? source, MarkupResult body, EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (source is not null && source.ContentId != Id) return ContentVersionErrors.UnknownSourceVersion(source.Id.Value);
        if (line.HasOpenVersion) return ContentVersionErrors.OpenVersionExists(language);
        UpdatedAt = now;
        return ContentVersion.StartDraft(Id, language, VersionNo.After(line.HighestVersionNo), source, body, actor.UserId, now);
    }

    /// <summary>A new material of the same kind whose first draft says what the given version says.</summary>
    public Result<ContentDuplicate> Duplicate(ContentVersion original, MarkupResult body, EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (original.ContentId != Id) return ContentVersionErrors.UnknownSourceVersion(original.Id.Value);
        var copy = Create(Type, now);
        return new ContentDuplicate(copy, ContentVersion.StartCopy(copy.Id, original, body, actor.UserId, now));
    }

    internal Result Delete(EditorialActor actor, ContentUsage usage, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Delete)) return EditorialVersionErrors.DeleteRequired;
        if (usage.CheckingQuizIds.Count > 0) return ContentErrors.CheckedByQuiz(usage.CheckingQuizIds);
        if (usage.LiveCourseIds.Count > 0) return ContentErrors.UsedInCourse(usage.LiveCourseIds);
        IsDeleted = true;
        UpdatedAt = now;
        return Result.Success();
    }

    public Result Restore(EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Delete)) return EditorialVersionErrors.DeleteRequired;
        IsDeleted = false;
        UpdatedAt = now;
        return Result.Success();
    }

    internal void RecordDraftChange(DateTimeOffset now) => UpdatedAt = now;

    internal void RecordPublication(DateTimeOffset now) => LastPublishedAt = now;
}
