using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;

namespace Materials.Domain.Contents;

public sealed class Content : AggregateRoot<ContentId>
{
    private Content()
    {
    }

    private Content(ContentId id, Slug slug, ContentType type, DateTimeOffset now)
        : base(id)
    {
        Slug = slug;
        Type = type;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Slug Slug { get; private set; }

    public ContentType Type { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? LastPublishedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public static Content Create(Slug slug, ContentType type, DateTimeOffset now) => new(ContentId.New(), slug, type, now);

    public Result<ContentVersion> StartVersion(
        LanguageCode language, VersionLine line, ContentVersion? source, MarkupResult body, EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (source is not null && source.ContentId != Id) return ContentVersionErrors.UnknownSourceVersion(source.Id.Value);
        if (line.HasOpenVersion) return ContentVersionErrors.OpenVersionExists(language);
        UpdatedAt = now;
        return ContentVersion.StartDraft(Id, language, VersionNo.After(line.HighestVersionNo), source, body, actor.UserId, now);
    }

    public Result Delete(EditorialActor actor, ContentUsage usage, IReadOnlyList<ContentVersion> publishedVersions, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Delete)) return EditorialVersionErrors.DeleteRequired;
        if (usage.CheckingQuizIds.Count > 0) return ContentErrors.CheckedByQuiz(usage.CheckingQuizIds);
        if (usage.LiveCourseIds.Count > 0) return ContentErrors.UsedInCourse(usage.LiveCourseIds);
        IsDeleted = true;
        UpdatedAt = now;
        foreach (var version in publishedVersions.OrderBy(v => v.Language.Value, StringComparer.Ordinal))
        {
            version.WithdrawWithDeletedContent();
            Raise(new VersionStateChanged(SubjectKind.Content, version.Id.Value, VersionState.Published, VersionState.Withdrawn, actor.UserId, WorkflowComments.Deleted, now));
            Raise(new ContentVersionWithdrawn(Id, Slug, version.Id, version.Language, now));
        }

        return Result.Success();
    }

    internal void RecordDraftChange(DateTimeOffset now) => UpdatedAt = now;

    internal void RecordPublication(DateTimeOffset now) => LastPublishedAt = now;
}
