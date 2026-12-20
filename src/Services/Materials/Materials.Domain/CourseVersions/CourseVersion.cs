using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;

namespace Materials.Domain.CourseVersions;

public sealed class CourseVersion : EditorialVersion<CourseVersionId>
{
    public const int MaxModules = 50;

    public const int MaxLessons = 200;

    private readonly List<CourseExperience> _experiences = [];
    private readonly List<CourseTag> _tags = [];
    private readonly List<CourseModule> _modules = [];
    private readonly List<CourseReference> _references = [];
    private readonly List<CourseMedia> _media = [];

    private CourseVersion()
    {
    }

    private CourseVersion(CourseVersionId id, CourseId courseId, LanguageCode language, VersionNo versionNo)
        : base(id, language, versionNo)
    {
        CourseId = courseId;
    }

    public CourseId CourseId { get; private set; }

    public IReadOnlyCollection<CourseExperience> Experiences => _experiences;

    public IReadOnlyCollection<CourseTag> Tags => _tags;

    public IReadOnlyCollection<CourseModule> Modules => _modules;

    public IReadOnlyCollection<CourseReference> References => _references;

    public IReadOnlyCollection<CourseMedia> Media => _media;

    public IReadOnlyList<ContentId> LessonContentIds => [.. _modules.SelectMany(m => m.Lessons).Select(l => l.ContentId).Distinct()];

    internal static CourseVersion StartDraft(
        CourseId courseId, LanguageCode language, VersionNo versionNo, CourseVersion? source, string userId, DateTimeOffset now)
    {
        var version = new CourseVersion(CourseVersionId.New(), courseId, language, versionNo);
        if (source is not null) version.CopyFrom(source, source.Title);
        version.StartedAsDraft(source?.SourceForCopyIn(language), userId, now);
        return version;
    }

    /// <summary>The first draft of another course, with everything the original has.</summary>
    internal static CourseVersion StartCopy(CourseId courseId, CourseVersion original, string userId, DateTimeOffset now)
    {
        var version = new CourseVersion(CourseVersionId.New(), courseId, original.Language, VersionNo.First);
        version.CopyFrom(original, CopyTitle(original.Title));
        version.StartedAsDraft(null, userId, now);
        return version;
    }

    private void CopyFrom(CourseVersion source, string title)
    {
        WriteBody(source.Body);
        Describe(title, source.Summary, source.DurationSec, source.Level, source.AgeBand, source.ReviewDueAt);
        _experiences.AddRange(source._experiences.Select(e => new CourseExperience(e.Code)));
        _tags.AddRange(source._tags.Select(t => new CourseTag(t.Code)));
        _modules.AddRange(source._modules.OrderBy(m => m.Order).Select(m => m.Copy()));
        _references.AddRange(source._references.Select(r => r.Copy()));
        _media.AddRange(source._media.Select(m => new CourseMedia(m.MediaId)));
    }

    internal Result Revise(EditorialActor actor, CourseRevision revision, MarkupResult body, IReadOnlyList<ValidationError> unknownCodes)
    {
        if (CheckEditable(actor).TryGetFailure(out var failure)) return failure;
        IReadOnlyList<ValidationError> broken = [.. unknownCodes, .. UnsupportedIn(body)];
        if (!body.IsValid || broken.Count > 0) return EditorialVersionErrors.InvalidDraft(body, broken);
        WriteBody(Body.From(body));
        _references.Clear();
        _references.AddRange(body.References.Select(CourseReference.From));
        _media.Clear();
        _media.AddRange(body.MediaIds.Select(id => new CourseMedia(id)));
        Describe(revision.Title, revision.Summary, revision.DurationSec, revision.Level, revision.AgeBand, revision.ReviewDueAt);
        _experiences.Clear();
        _experiences.AddRange(revision.Experiences.Select(code => new CourseExperience(code)));
        _tags.Clear();
        _tags.AddRange(revision.Tags.Select(code => new CourseTag(code)));
        ReviseModules(revision.Modules);
        return Result.Success();
    }

    internal Result Publish(
        EditorialActor actor, string? comment, MarkupResult body, IReadOnlyList<ValidationError> brokenReferences,
        IReadOnlySet<ContentId> publishedLessons, DateTimeOffset now)
    {
        if (CheckPublishable(actor, comment, _experiences.Count > 0).TryGetFailure(out var failure)) return failure;
        if (_modules.Count == 0 || _modules.Any(m => m.Lessons.Count == 0)) return CourseVersionErrors.LessonsRequired;
        if (!body.IsValid) return EditorialVersionErrors.InvalidBody(body.Errors);
        if (brokenReferences.Count > 0) return EditorialVersionErrors.BrokenReferences(brokenReferences);
        if (UnpublishedLessons(publishedLessons) is { Count: > 0 } unpublished) return CourseVersionErrors.LessonsNotPublished(Language, unpublished);
        MarkPublished(actor, comment, now);
        Raise(new CourseVersionPublished(
            CourseId, Id, Language,
            [.. _experiences.Select(e => e.Code)], [.. _tags.Select(t => t.Code)], now));
        return Result.Success();
    }

    protected override IDomainEvent Withdrawn(DateTimeOffset now) => new CourseVersionWithdrawn(CourseId, Id, Language, now);

    // A course has no bibliography and no reader state for a checklist, so its body can use neither.
    private static IEnumerable<ValidationError> UnsupportedIn(MarkupResult body)
        =>
        [
            .. body.Citations.Select(c => new ValidationError(CatalogErrorCodes.UnknownSource, $"Źródło '{c.Code}' nie istnieje: kurs nie ma bibliografii.", c.Line)),
            .. body.ChecklistItems.Select(item => item.BlockId).Distinct().Select(blockId => ValidationError.ForField(
                "bodyMarkdown", CatalogErrorCodes.NotAllowed, $"Lista do odhaczania '{blockId}' nie jest dozwolona w treści kursu.")),
        ];

    private List<ContentId> UnpublishedLessons(IReadOnlySet<ContentId> publishedLessons)
        => [.. LessonContentIds.Where(id => !publishedLessons.Contains(id))];

    private void ReviseModules(IReadOnlyList<ModulePlan> plans)
    {
        var existing = _modules.OrderBy(m => m.Order).ToList();
        for (var i = 0; i < plans.Count; i++)
        {
            var module = i < existing.Count ? existing[i] : CourseModule.Create(i, plans[i].Title);
            module.Revise(i, plans[i].Title, plans[i].Lessons);
            if (i >= existing.Count)
            {
                _modules.Add(module);
            }
        }

        foreach (var removed in existing.Skip(plans.Count))
        {
            _modules.Remove(removed);
        }
    }
}
