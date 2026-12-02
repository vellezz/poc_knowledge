using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;

namespace Materials.Domain.ContentVersions;

public sealed class ContentVersion : EditorialVersion<ContentVersionId>
{
    public const int MinAppVersionMaxLength = 20;
    public const int LabelMaxLength = 300;
    public const int UrlMaxLength = 2000;
    public const int DoiMaxLength = 200;
    public const int SourceCodeMaxLength = CodeFormat.DefaultMaxLength;

    public const int MaxItems = 100;

    private readonly List<VersionExperience> _experiences = [];
    private readonly List<VersionTag> _tags = [];
    private readonly List<VersionPerson> _people = [];
    private readonly List<VersionSource> _sources = [];
    private readonly List<VersionFollowUp> _followUps = [];
    private readonly List<VersionReference> _references = [];
    private readonly List<VersionMedia> _media = [];

    private ContentVersion()
    {
    }

    private ContentVersion(ContentVersionId id, ContentId contentId, LanguageCode language, VersionNo versionNo)
        : base(id, language, versionNo)
    {
        ContentId = contentId;
    }

    public ContentId ContentId { get; private set; }

    public CompletionRule Completion { get; private set; } = CompletionRule.None;

    public Body Body { get; private set; } = null!;

    public string? MinAppVersion { get; private set; }

    public bool AllowOffline { get; private set; }

    public long? OfflineSizeBytes { get; private set; }

    public IReadOnlyCollection<VersionExperience> Experiences => _experiences;

    public IReadOnlyCollection<VersionTag> Tags => _tags;

    public IReadOnlyCollection<VersionPerson> People => _people;

    public IReadOnlyCollection<VersionSource> Sources => _sources;

    public IReadOnlyCollection<VersionFollowUp> FollowUps => _followUps;

    public IReadOnlyCollection<VersionReference> References => _references;

    public IReadOnlyCollection<VersionMedia> Media => _media;

    public bool HasCompletionCondition => Completion.Percent is not null || _references.Any(r => r.RequiredForCompletion);

    protected override SubjectKind Subject => SubjectKind.Content;

    internal static ContentVersion StartDraft(
        ContentId contentId, LanguageCode language, VersionNo versionNo, ContentVersion? source, MarkupResult body, string userId, DateTimeOffset now)
    {
        var version = new ContentVersion(ContentVersionId.New(), contentId, language, versionNo);
        if (source is null)
        {
            version.Write(ContentRevision.Empty, body);
        }
        else if (body.IsValid)
        {
            version.Write(ContentRevision.CopyOf(source), body);
        }
        else
        {
            version.WriteVerbatim(ContentRevision.CopyOf(source), source);
        }

        version.StartedAsDraft(source?.SourceForCopyIn(language), userId, now);
        return version;
    }

    public Result Revise(
        Content content, EditorialActor actor, byte[] expectedRowVersion, ContentRevision revision, MarkupResult markup,
        IReadOnlyList<ValidationError> unknownCodes, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (State != VersionState.Draft) return EditorialVersionErrors.NotEditable;
        if (!IsAt(expectedRowVersion)) return EditorialVersionErrors.StaleDraft;
        if (!markup.IsValid || unknownCodes.Count > 0) return ContentVersionErrors.InvalidDraft(markup, unknownCodes);
        Write(revision, markup);
        content.RecordDraftChange(now);
        return Result.Success();
    }

    public Result Publish(
        Content content, ContentVersion? currentPublication, EditorialActor actor, string? comment, MarkupResult body,
        IReadOnlyList<ValidationError> brokenReferences, DateTimeOffset now)
    {
        if (State != VersionState.Approved) return EditorialVersionErrors.InvalidTransition(State, VersionState.Published);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        if (_experiences.Count == 0) return ContentVersionErrors.ExperienceRequired;
        if (!HasCompletionCondition) return ContentVersionErrors.CompletionConditionRequired;
        if (!body.IsValid) return ContentVersionErrors.InvalidBody(body.Errors);
        if (brokenReferences.Count > 0) return ContentVersionErrors.BrokenReferences(brokenReferences);
        currentPublication?.WithdrawAsSuperseded(actor, now);
        State = VersionState.Published;
        PublishedAt = now;
        content.RecordPublication(now);
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Approved, VersionState.Published, actor.UserId, CommentText(comment), now));
        Raise(new ContentVersionPublished(
            ContentId, content.Slug, content.Type, Id, Language,
            [.. _experiences.Select(e => e.Code)], [.. _tags.Select(t => t.Code)], IsMajorChange, now));
        return Result.Success();
    }

    public Result Withdraw(Content content, EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (State != VersionState.Published) return EditorialVersionErrors.InvalidTransition(State, VersionState.Withdrawn);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        State = VersionState.Withdrawn;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Published, VersionState.Withdrawn, actor.UserId, CommentText(comment), now));
        Raise(new ContentVersionWithdrawn(ContentId, content.Slug, Id, Language, now));
        return Result.Success();
    }

    internal void WithdrawWithDeletedContent() => State = VersionState.Withdrawn;

    private void WithdrawAsSuperseded(EditorialActor publisher, DateTimeOffset now)
    {
        State = VersionState.Withdrawn;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Published, VersionState.Withdrawn, publisher.UserId, WorkflowComments.Superseded, now));
    }

    private void Write(ContentRevision revision, MarkupResult markup)
    {
        Body = Body.From(markup);
        WriteFields(revision);
        Replace(_references, ReferenceList.Build(markup.References, revision.FollowUps, revision.RequiredQuizIds));
        Replace(_media, markup.MediaCodes
            .Select(code => ExternalId.TryParse(code, out var id) ? id : throw new InvalidOperationException($"Niepoprawny kod medium '{code}' w poprawnej treści."))
            .Distinct()
            .Select(id => new VersionMedia(id)));
    }

    private void WriteVerbatim(ContentRevision revision, ContentVersion source)
    {
        Body = source.Body.Copy();
        WriteFields(revision);
        Replace(_references, source._references.Select(r => r.Copy()));
        Replace(_media, source._media.Select(m => new VersionMedia(m.MediaId)));
    }

    private void WriteFields(ContentRevision revision)
    {
        Describe(revision.Title, revision.Summary, revision.DurationSec, revision.Level, revision.AgeBand, revision.ReviewDueAt, revision.IsMajorChange);
        Completion = revision.Completion;
        MinAppVersion = revision.MinAppVersion;
        AllowOffline = revision.AllowOffline;
        OfflineSizeBytes = revision.OfflineSizeBytes;

        Replace(_experiences, revision.Experiences.Select(code => new VersionExperience(code)));
        Replace(_tags, revision.Tags.Select(code => new VersionTag(code)));
        Replace(_people, revision.Persons.Select((p, i) => new VersionPerson(p.Code, p.Role, i)));
        Replace(_sources, revision.Sources.Select((s, i) => new VersionSource(s, i)));
        Replace(_followUps, revision.FollowUps.Select((f, i) => new VersionFollowUp(f, i)));
    }

    private static void Replace<T>(List<T> collection, IEnumerable<T> items)
    {
        var replacement = items.ToList();
        collection.Clear();
        collection.AddRange(replacement);
    }
}
