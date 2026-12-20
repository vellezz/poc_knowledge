using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;

namespace Materials.Domain.ContentVersions;

public sealed class ContentVersion : EditorialVersion<ContentVersionId>
{
    public const int MinAppVersionMaxLength = 20;
    public const int LabelMaxLength = 300;
    public const int UrlMaxLength = 2000;
    public const int DoiMaxLength = 200;
    public const int SourceCodeMaxLength = CodeFormat.DefaultMaxLength;

    private readonly List<VersionExperience> _experiences = [];
    private readonly List<VersionTag> _tags = [];
    private readonly List<VersionPerson> _people = [];
    private readonly List<VersionSource> _sources = [];
    private readonly List<VersionFollowUp> _followUps = [];
    private readonly List<VersionReference> _references = [];
    private readonly List<VersionMedia> _media = [];
    private readonly List<VersionChecklistItem> _checklistItems = [];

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

    public string? MinAppVersion { get; private set; }

    public IReadOnlyCollection<VersionExperience> Experiences => _experiences;

    public IReadOnlyCollection<VersionTag> Tags => _tags;

    public IReadOnlyCollection<VersionPerson> People => _people;

    public IReadOnlyCollection<VersionSource> Sources => _sources;

    public IReadOnlyCollection<VersionFollowUp> FollowUps => _followUps;

    public IReadOnlyCollection<VersionReference> References => _references;

    public IReadOnlyCollection<VersionMedia> Media => _media;

    public IReadOnlyCollection<VersionChecklistItem> ChecklistItems => _checklistItems;

    public bool HasCompletionCondition => Completion.Percent is not null || _references.Any(r => r.RequiredForCompletion);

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

    // The first draft of another material: the same words under a title that tells the two apart, and no language it would be a translation of.
    internal static ContentVersion StartCopy(ContentId contentId, ContentVersion original, MarkupResult body, string userId, DateTimeOffset now)
    {
        var version = new ContentVersion(ContentVersionId.New(), contentId, original.Language, VersionNo.First);
        var revision = ContentRevision.CopyOf(original, CopyTitle(original.Title));
        if (body.IsValid)
        {
            version.Write(revision, body);
        }
        else
        {
            version.WriteVerbatim(revision, original);
        }

        version.StartedAsDraft(null, userId, now);
        return version;
    }

    private static string CopyTitle(string title)
    {
        const string mark = " (kopia)";
        return title.Length + mark.Length > TitleMaxLength ? title[..(TitleMaxLength - mark.Length)] + mark : title + mark;
    }

    internal Result Revise(EditorialActor actor, ContentRevision revision, MarkupResult markup, IReadOnlyList<ValidationError> unknownCodes)
    {
        if (CheckEditable(actor).TryGetFailure(out var failure)) return failure;
        IReadOnlyList<ValidationError> broken = [.. unknownCodes, .. revision.ErrorsAgainst(markup)];
        if (!markup.IsValid || broken.Count > 0) return EditorialVersionErrors.InvalidDraft(markup, broken);
        Write(revision, markup);
        return Result.Success();
    }

    internal Result Publish(
        Content content, EditorialActor actor, string? comment, MarkupResult body, IReadOnlyList<ValidationError> brokenReferences, DateTimeOffset now)
    {
        if (CheckPublishable(actor, comment, _experiences.Count > 0).TryGetFailure(out var failure)) return failure;
        if (!HasCompletionCondition) return ContentVersionErrors.CompletionConditionRequired;
        if (!body.IsValid) return EditorialVersionErrors.InvalidBody(body.Errors);
        if (brokenReferences.Count > 0) return EditorialVersionErrors.BrokenReferences(brokenReferences);
        MarkPublished(actor, comment, now);
        Raise(new ContentVersionPublished(
            ContentId, content.Type, Id, Language,
            [.. _experiences.Select(e => e.Code)], [.. _tags.Select(t => t.Code)], now));
        return Result.Success();
    }

    protected override IDomainEvent Withdrawn(DateTimeOffset now) => new ContentVersionWithdrawn(ContentId, Id, Language, now);

    private void Write(ContentRevision revision, MarkupResult markup)
    {
        WriteBody(Body.From(markup));
        WriteFields(revision);
        Replace(_references, ReferenceList.Build(markup.References, revision.FollowUps, revision.RequiredQuizIds));
        Replace(_media, markup.MediaIds.Select(id => new VersionMedia(id)));
        Replace(_checklistItems, markup.ChecklistItems.Select(item => new VersionChecklistItem(item.BlockId, item.ItemId)));
    }

    private void WriteVerbatim(ContentRevision revision, ContentVersion source)
    {
        WriteBody(source.Body);
        WriteFields(revision);
        Replace(_references, source._references.Select(r => r.Copy()));
        Replace(_media, source._media.Select(m => new VersionMedia(m.MediaId)));
        Replace(_checklistItems, source._checklistItems.Select(item => new VersionChecklistItem(item.BlockId, item.ItemId)));
    }

    private void WriteFields(ContentRevision revision)
    {
        Describe(revision.Title, revision.Summary, revision.DurationSec, revision.Level, revision.AgeBand, revision.ReviewDueAt);
        Completion = revision.Completion;
        MinAppVersion = revision.MinAppVersion;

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
