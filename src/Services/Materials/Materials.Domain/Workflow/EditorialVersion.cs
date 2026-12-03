using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Workflow.Events;

namespace Materials.Domain.Workflow;

public abstract class EditorialVersion<TId> : AggregateRoot<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
{
    public const int TitleMaxLength = 300;

    public const int ShortCodeMaxLength = 32;

    public const int MaxCommentLength = 2000;

    public const int MaxItems = 100;

    public static IReadOnlyList<VersionState> OpenStates { get; } = [VersionState.Draft, VersionState.InReview, VersionState.Approved];

    protected EditorialVersion()
    {
    }

    protected EditorialVersion(TId id, LanguageCode language, VersionNo versionNo)
        : base(id)
    {
        Language = language;
        VersionNo = versionNo;
        State = VersionState.Draft;
    }

    public LanguageCode Language { get; private set; }

    public VersionNo VersionNo { get; private set; }

    public VersionState State { get; protected set; }

    public string Title { get; private set; } = string.Empty;

    public string? Summary { get; private set; }

    public int? DurationSec { get; private set; }

    public string? Level { get; private set; }

    public string? AgeBand { get; private set; }

    public string? ReviewComment { get; private set; }

    public DateTimeOffset? PublishedAt { get; protected set; }

    public DateOnly? ReviewDueAt { get; private set; }

    public bool IsMajorChange { get; private set; }

    public TId? SourceVersionId { get; private set; }

    public long RowVersion { get; private set; }

    protected abstract SubjectKind Subject { get; }

    public TId? SourceForCopyIn(LanguageCode language) => Language == language ? SourceVersionId : Id;

    public Result SubmitForReview(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.Draft) return EditorialVersionErrors.InvalidTransition(State, VersionState.InReview);
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        State = VersionState.InReview;
        ReviewComment = null;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Draft, VersionState.InReview, actor.UserId, CommentText(comment), now));
        return Result.Success();
    }

    public Result Approve(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.InReview) return EditorialVersionErrors.InvalidTransition(State, VersionState.Approved);
        if (!actor.Can(EditorialPermission.Review)) return EditorialVersionErrors.ReviewRequired;
        State = VersionState.Approved;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.InReview, VersionState.Approved, actor.UserId, CommentText(comment), now));
        return Result.Success();
    }

    public Result Reject(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.InReview) return EditorialVersionErrors.InvalidTransition(State, VersionState.Draft);
        if (!actor.Can(EditorialPermission.Review)) return EditorialVersionErrors.ReviewRequired;
        if (string.IsNullOrWhiteSpace(comment)) return EditorialVersionErrors.CommentRequired;
        State = VersionState.Draft;
        ReviewComment = comment.Trim();
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.InReview, VersionState.Draft, actor.UserId, ReviewComment, now));
        return Result.Success();
    }

    public Result SendBackToDraft(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.Approved) return EditorialVersionErrors.InvalidTransition(State, VersionState.Draft);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        State = VersionState.Draft;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Approved, VersionState.Draft, actor.UserId, CommentText(comment), now));
        return Result.Success();
    }

    protected void MarkWithdrawn(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        State = VersionState.Withdrawn;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Published, VersionState.Withdrawn, actor.UserId, comment, now));
    }

    protected void StartedAsDraft(TId? sourceVersionId, string userId, DateTimeOffset now)
    {
        SourceVersionId = sourceVersionId;
        Raise(new VersionStateChanged(Subject, Id.Value, null, VersionState.Draft, userId, null, now));
    }

    protected void Describe(
        string title, string? summary, int? durationSec, string? level, string? ageBand, DateOnly? reviewDueAt, bool isMajorChange)
    {
        Title = title;
        Summary = summary;
        DurationSec = durationSec;
        Level = level;
        AgeBand = ageBand;
        ReviewDueAt = reviewDueAt;
        IsMajorChange = isMajorChange;
    }

    protected static string? CommentText(string? comment) => string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

    protected static bool IsTooLong(string? comment) => comment is not null && comment.Trim().Length > MaxCommentLength;
}
