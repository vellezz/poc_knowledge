using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Workflow;

namespace Materials.Domain.CourseVersions;

public sealed class CourseVersion : EditorialVersion<CourseVersionId>
{
    public const int MaxModules = 50;

    public const int MaxLessons = 200;

    private readonly List<CourseExperience> _experiences = [];
    private readonly List<CourseTag> _tags = [];
    private readonly List<CourseModule> _modules = [];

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

    public IReadOnlyList<ContentId> LessonContentIds => [.. _modules.SelectMany(m => m.Lessons).Select(l => l.ContentId).Distinct()];

    protected override SubjectKind Subject => SubjectKind.Course;

    internal static CourseVersion StartDraft(
        CourseId courseId, LanguageCode language, VersionNo versionNo, CourseVersion? source, string userId, DateTimeOffset now)
    {
        var version = new CourseVersion(CourseVersionId.New(), courseId, language, versionNo);
        if (source is not null)
        {
            version.Describe(source.Title, source.Summary, source.DurationSec, source.Level, source.AgeBand, source.ReviewDueAt, isMajorChange: false);
            version._experiences.AddRange(source._experiences.Select(e => new CourseExperience(e.Code)));
            version._tags.AddRange(source._tags.Select(t => new CourseTag(t.Code)));
            version._modules.AddRange(source._modules.OrderBy(m => m.Order).Select(m => m.Copy()));
        }

        version.StartedAsDraft(source?.SourceForCopyIn(language), userId, now);
        return version;
    }

    internal Result Revise(EditorialActor actor, CourseRevision revision, IReadOnlyList<ValidationError> unknownCodes)
    {
        if (CheckEditable(actor).TryGetFailure(out var failure)) return failure;
        if (unknownCodes.Count > 0) return CourseVersionErrors.InvalidDraft(unknownCodes);
        Describe(revision.Title, revision.Summary, revision.DurationSec, revision.Level, revision.AgeBand, revision.ReviewDueAt, revision.IsMajorChange);
        _experiences.Clear();
        _experiences.AddRange(revision.Experiences.Select(code => new CourseExperience(code)));
        _tags.Clear();
        _tags.AddRange(revision.Tags.Select(code => new CourseTag(code)));
        ReviseModules(revision.Modules);
        return Result.Success();
    }

    internal Result Publish(Course course, EditorialActor actor, string? comment, IReadOnlySet<ContentId> publishedLessons, DateTimeOffset now)
    {
        if (CheckPublishable(actor, comment, _experiences.Count > 0).TryGetFailure(out var failure)) return failure;
        if (_modules.Count == 0 || _modules.Any(m => m.Lessons.Count == 0)) return CourseVersionErrors.LessonsRequired;
        if (UnpublishedLessons(publishedLessons) is { Count: > 0 } unpublished) return CourseVersionErrors.LessonsNotPublished(Language, unpublished);
        MarkPublished(actor, comment, now);
        Raise(new CourseVersionPublished(
            CourseId, course.Slug, Id, Language,
            [.. _experiences.Select(e => e.Code)], [.. _tags.Select(t => t.Code)], IsMajorChange, now));
        return Result.Success();
    }

    protected override IDomainEvent Withdrawn(Slug subjectSlug, DateTimeOffset now) => new CourseVersionWithdrawn(CourseId, subjectSlug, Id, Language, now);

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
