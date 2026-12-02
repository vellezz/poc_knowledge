using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress.Events;
using Materials.Domain.Library.Quizzes;

namespace Materials.Domain.Library.Progress;

public sealed class ContentProgress : AggregateRoot<ContentProgressId>
{
    public const int MaxPercent = 100;

    public const int MaxSecondsPerReport = 86_400;

    private readonly List<ReadingPosition> _positions = [];

    private ContentProgress()
    {
    }

    private ContentProgress(ContentProgressId id, UserId userId, Guid contentId)
        : base(id)
    {
        UserId = userId;
        ContentId = contentId;
        Status = UserContentStatus.Started;
        FirstOpenedAt = DateTimeOffset.MaxValue;
        LastActivityAt = DateTimeOffset.MinValue;
        ClientUpdatedAt = DateTimeOffset.MinValue;
    }

    public UserId UserId { get; private set; }

    public Guid ContentId { get; private set; }

    public Guid LastVersionId { get; private set; }

    public int ProgressPercent { get; private set; }

    public int MaxPosition { get; private set; }

    public long TimeSpentSec { get; private set; }

    public UserContentStatus Status { get; private set; }

    public DateTimeOffset FirstOpenedAt { get; private set; }

    public DateTimeOffset LastActivityAt { get; private set; }

    public DateTimeOffset? ReadingThresholdMetAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset ClientUpdatedAt { get; private set; }

    public IReadOnlyList<ReadingPosition> Positions => _positions;

    public static ContentProgress NotStarted(UserId userId, Guid contentId) => new(ContentProgressId.New(), userId, contentId);

    public Result Open(VersionFacts version, ProgressReport opening, PassedQuizzes passed)
    {
        Merge(version, opening);
        Raise(new ContentOpened(UserId, ContentId, version.VersionId, version.Language, opening.At));
        CompleteWhenSatisfied(version, passed);
        return Result.Success();
    }

    public Result Report(VersionFacts version, ProgressReport report, PassedQuizzes passed)
    {
        Merge(version, report);
        CompleteWhenSatisfied(version, passed);
        return Result.Success();
    }

    public void NoteQuizPassed(VersionFacts version, PassedQuizzes passed) => CompleteWhenSatisfied(version, passed);

    private void Merge(VersionFacts version, ProgressReport report)
    {
        var languagePosition = MovePosition(version.Language, report);
        var latest = LastActivityAt <= report.At;
        ProgressPercent = Math.Max(ProgressPercent, report.Percent ?? 0);
        if (latest || LastVersionId == version.VersionId) MaxPosition = languagePosition;
        TimeSpentSec += report.TimeSpentSeconds ?? 0;
        if (latest) LastVersionId = version.VersionId;
        if (report.At < FirstOpenedAt) FirstOpenedAt = report.At;
        if (LastActivityAt < report.At) LastActivityAt = report.At;
        if (ClientUpdatedAt < report.At) ClientUpdatedAt = report.At;
        if (ReadingThresholdMetAt is null && version.Completion.ReadingSatisfiedBy(ProgressPercent, TimeSpentSec)) ReadingThresholdMetAt = report.At;
    }

    private int MovePosition(LanguageCode language, ProgressReport report)
    {
        var stored = _positions.SingleOrDefault(p => p.Language == language);
        if (report.Position is not { } position) return stored?.Position ?? 0;
        if (stored is not null) stored.MoveForwardTo(position, report.ReceivedAt);
        else _positions.Add(new ReadingPosition(UserId, ContentId, language, position, report.ReceivedAt));
        return Math.Max(stored?.Position ?? 0, position);
    }

    private void CompleteWhenSatisfied(VersionFacts version, PassedQuizzes passed)
    {
        var policy = version.Completion;
        if (Status == UserContentStatus.Completed) return;
        if (version.ContentId != ContentId) return;
        if (ReadingThresholdMetAt is not { } readingMetAt) return;
        if (!policy.IsSatisfiedBy(ProgressPercent, TimeSpentSec, passed.CountOf(policy.RequiredQuizzes))) return;
        var completedAt = passed.LastOf(policy.RequiredQuizzes) is { } quizAt && quizAt > readingMetAt ? quizAt : readingMetAt;
        Status = UserContentStatus.Completed;
        CompletedAt = completedAt;
        Raise(new ContentCompleted(UserId, ContentId, version.VersionId, version.Language, completedAt));
    }
}
