using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Workflow;

public abstract class EditorialVersion<TId> : AggregateRoot<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
{
    public const int TitleMaxLength = 300;

    /// <summary>The title a copy starts with, so that the two can be told apart on a list.</summary>
    protected static string CopyTitle(string title)
    {
        const string mark = " (kopia)";
        return title.Length + mark.Length > TitleMaxLength ? title[..(TitleMaxLength - mark.Length)] + mark : title + mark;
    }

    public const int ShortCodeMaxLength = 32;

    public const int MaxCommentLength = 2000;

    public const int MaxItems = 100;

    public static IReadOnlyList<VersionState> OpenStates { get; } = [VersionState.Draft, VersionState.InReview, VersionState.Approved];

    private readonly List<WorkflowLogEntry> _workflowLog = [];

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

    public VersionState State { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Summary { get; private set; }

    public Body Body { get; private set; } = Body.Empty;

    public int? DurationSec { get; private set; }

    public string? Level { get; private set; }

    public string? AgeBand { get; private set; }

    public string? ReviewComment { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public DateOnly? ReviewDueAt { get; private set; }

    /// <summary>When the approved version is to be published by itself; null when nobody planned it.</summary>
    public DateTimeOffset? PublishAt { get; private set; }

    /// <summary>Who planned the publication; the version is published in that person's name.</summary>
    public string? PublishBy { get; private set; }

    public TId? SourceVersionId { get; private set; }

    public long RowVersion { get; private set; }

    public IReadOnlyCollection<WorkflowLogEntry> WorkflowLog => _workflowLog;

    public TId? SourceForCopyIn(LanguageCode language) => Language == language ? SourceVersionId : Id;

    public Result SubmitForReview(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.Draft) return EditorialVersionErrors.InvalidTransition(State, VersionState.InReview);
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        State = VersionState.InReview;
        ReviewComment = null;
        Log(VersionState.Draft, VersionState.InReview, actor.UserId, CommentText(comment), now);
        return Result.Success();
    }

    public Result Approve(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.InReview) return EditorialVersionErrors.InvalidTransition(State, VersionState.Approved);
        if (!actor.Can(EditorialPermission.Review)) return EditorialVersionErrors.ReviewRequired;
        State = VersionState.Approved;
        Log(VersionState.InReview, VersionState.Approved, actor.UserId, CommentText(comment), now);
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
        Log(VersionState.InReview, VersionState.Draft, actor.UserId, ReviewComment, now);
        return Result.Success();
    }

    /// <summary>The author takes back a text nobody has reviewed yet, to keep working on it.</summary>
    public Result RecallFromReview(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.InReview) return EditorialVersionErrors.InvalidTransition(State, VersionState.Draft);
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        State = VersionState.Draft;
        Log(VersionState.InReview, VersionState.Draft, actor.UserId, CommentText(comment), now);
        return Result.Success();
    }

    /// <summary>A remark in the talk about the version; the state stays as it was.</summary>
    public Result Comment(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (string.IsNullOrWhiteSpace(comment)) return EditorialVersionErrors.RemarkRequired;
        if (!actor.Can(EditorialPermission.Write) && !actor.Can(EditorialPermission.Review)) return EditorialVersionErrors.WriteRequired;
        Log(State, State, actor.UserId, comment.Trim(), now);
        return Result.Success();
    }

    public Result SendBackToDraft(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.Approved) return EditorialVersionErrors.InvalidTransition(State, VersionState.Draft);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        State = VersionState.Draft;
        ForgetPlan();
        Log(VersionState.Approved, VersionState.Draft, actor.UserId, CommentText(comment), now);
        return Result.Success();
    }

    /// <summary>The approved version is to be published by itself at the given time.</summary>
    public Result SchedulePublication(EditorialActor actor, DateTimeOffset? at, DateTimeOffset now)
    {
        if (State != VersionState.Approved) return EditorialVersionErrors.InvalidTransition(State, VersionState.Published);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        if (at is null) return EditorialVersionErrors.PublishAtRequired;
        if (at <= now) return EditorialVersionErrors.PublishAtInPast;
        PublishAt = at;
        PublishBy = actor.UserId;
        return Result.Success();
    }

    public Result CancelPublication(EditorialActor actor)
    {
        if (State != VersionState.Approved) return EditorialVersionErrors.InvalidTransition(State, VersionState.Published);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        ForgetPlan();
        return Result.Success();
    }

    /// <summary>The planned publication was refused; the reason joins the talk about the version and the plan is dropped, so it is not tried for ever.</summary>
    public void GiveUpPublication(Failure failure, DateTimeOffset now)
    {
        var reason = string.Join(" ", [failure.Message, .. failure.Errors.Select(e => e.Message)]);
        var comment = $"Zaplanowana publikacja nie udała się. {reason}";
        Log(State, State, PublishBy ?? string.Empty, comment[..Math.Min(comment.Length, MaxCommentLength)], now);
        ForgetPlan();
    }

    public Result Withdraw(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.Published) return EditorialVersionErrors.InvalidTransition(State, VersionState.Withdrawn);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        MarkWithdrawn(actor, CommentText(comment), now);
        Raise(Withdrawn(now));
        return Result.Success();
    }

    /// <summary>A draft nobody needs goes away with its log; a version that anybody has reviewed or read stays.</summary>
    public Result CheckDiscardable(EditorialActor actor)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (State != VersionState.Draft) return EditorialVersionErrors.NotDiscardable;
        return Result.Success();
    }

    /// <summary>The editor has brought the translation up to the given version of the source language.</summary>
    public Result ConfirmTranslation(EditorialActor actor, TId? currentSourceVersionId)
    {
        if (CheckEditable(actor).TryGetFailure(out var failure)) return failure;
        if (currentSourceVersionId is null) return EditorialVersionErrors.NotTranslation;
        SourceVersionId = currentSourceVersionId;
        return Result.Success();
    }

    internal void WithdrawAsSuperseded(EditorialActor publisher, DateTimeOffset now) => MarkWithdrawn(publisher, WorkflowComments.Superseded, now);

    internal void WithdrawWithDeletedSubject(EditorialActor actor, DateTimeOffset now)
    {
        MarkWithdrawn(actor, WorkflowComments.Deleted, now);
        Raise(Withdrawn(now));
    }

    protected abstract IDomainEvent Withdrawn(DateTimeOffset now);

    protected Result CheckEditable(EditorialActor actor)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (State != VersionState.Draft) return EditorialVersionErrors.NotEditable;
        return Result.Success();
    }

    protected Result CheckPublishable(EditorialActor actor, string? comment, bool hasExperiences)
    {
        if (IsTooLong(comment)) return EditorialVersionErrors.CommentTooLong(MaxCommentLength);
        if (State != VersionState.Approved) return EditorialVersionErrors.InvalidTransition(State, VersionState.Published);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        if (!hasExperiences) return EditorialVersionErrors.ExperienceRequired;
        return Result.Success();
    }

    protected void MarkPublished(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        State = VersionState.Published;
        PublishedAt = now;
        ForgetPlan();
        Log(VersionState.Approved, VersionState.Published, actor.UserId, CommentText(comment), now);
    }

    private void MarkWithdrawn(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        State = VersionState.Withdrawn;
        Log(VersionState.Published, VersionState.Withdrawn, actor.UserId, comment, now);
    }

    protected void StartedAsDraft(TId? sourceVersionId, string userId, DateTimeOffset now)
    {
        SourceVersionId = sourceVersionId;
        Log(null, VersionState.Draft, userId, null, now);
    }

    protected void Describe(
        string title, string? summary, int? durationSec, string? level, string? ageBand, DateOnly? reviewDueAt)
    {
        Title = title;
        Summary = summary;
        DurationSec = durationSec;
        Level = level;
        AgeBand = ageBand;
        ReviewDueAt = reviewDueAt;
    }

    protected void WriteBody(Body body) => Body = body;

    private void Log(VersionState? from, VersionState to, string userId, string? comment, DateTimeOffset at)
        => _workflowLog.Add(new WorkflowLogEntry(from, to, userId, comment, at));

    private void ForgetPlan()
    {
        PublishAt = null;
        PublishBy = null;
    }

    private static string? CommentText(string? comment) => string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

    private static bool IsTooLong(string? comment) => comment is not null && comment.Trim().Length > MaxCommentLength;
}
