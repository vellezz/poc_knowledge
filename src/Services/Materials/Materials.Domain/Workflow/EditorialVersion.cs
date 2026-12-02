using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Workflow.Events;

namespace Materials.Domain.Workflow;

/// <summary>
/// Wersja objęta obiegiem redakcyjnym (materiał albo kurs) w linii języka rodzica: opis, stan obiegu i jego skutki
/// (<c>PublishedAt</c>, uwaga recenzji), źródło tłumaczenia. Operacje obiegu wspólne dla obu rodzajów wersji są tutaj;
/// publikację i wycofanie (z ich zdarzeniami) mają podklasy. Każda zmiana stanu podnosi <see cref="VersionStateChanged"/>
/// (wpis dziennika obiegu).
/// </summary>
public abstract class EditorialVersion<TId> : AggregateRoot<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId
{
    public const int TitleMaxLength = 300;

    /// <summary>Limit krótkich kodów opisu: <c>Level</c>, <c>AgeBand</c> (D12).</summary>
    public const int ShortCodeMaxLength = 32;

    public const int MaxCommentLength = 2000;

    /// <summary>Stany wersji otwartej (w pracy); w linii języka może być najwyżej jedna otwarta wersja.</summary>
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

    /// <summary>Zmiana istotna: opisuje zmianę wprowadzoną tą wersją (nie przechodzi na kopię).</summary>
    public bool IsMajorChange { get; private set; }

    /// <summary>Wersja, z której powstało tłumaczenie (D7).</summary>
    public TId? SourceVersionId { get; private set; }

    /// <summary>Znacznik współbieżności wiersza (klient odsyła go w <c>If-Match</c>; zapis jednostki pracy go sprawdza).</summary>
    public byte[] RowVersion { get; private set; } = [];

    protected abstract SubjectKind Subject { get; }

    /// <summary>
    /// Źródło tłumaczenia kopii tej wersji w języku <paramref name="language"/>: kopia w tym samym języku pozostaje
    /// tłumaczeniem tego samego źródła, w innym — źródłem jest ta wersja.
    /// </summary>
    public TId? SourceForCopyIn(LanguageCode language) => Language == language ? SourceVersionId : Id;

    /// <summary>Autor oddaje szkic do recenzji. Uwaga z poprzedniej recenzji znika.</summary>
    public Result SubmitForReview(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (State != VersionState.Draft) return EditorialVersionErrors.InvalidTransition(State, VersionState.InReview);
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        State = VersionState.InReview;
        ReviewComment = null;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Draft, VersionState.InReview, actor.UserId, CommentText(comment), now));
        return Result.Success();
    }

    /// <summary>Recenzent zatwierdza wersję w recenzji; od tej chwili można ją opublikować.</summary>
    public Result Approve(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (State != VersionState.InReview) return EditorialVersionErrors.InvalidTransition(State, VersionState.Approved);
        if (!actor.Can(EditorialPermission.Review)) return EditorialVersionErrors.ReviewRequired;
        State = VersionState.Approved;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.InReview, VersionState.Approved, actor.UserId, CommentText(comment), now));
        return Result.Success();
    }

    /// <summary>
    /// Recenzent odrzuca wersję w recenzji: wraca do szkicu, a wymagany komentarz zostaje przy wersji jako uwaga recenzji
    /// dla autora.
    /// </summary>
    public Result Reject(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (State != VersionState.InReview) return EditorialVersionErrors.InvalidTransition(State, VersionState.Draft);
        if (!actor.Can(EditorialPermission.Review)) return EditorialVersionErrors.ReviewRequired;
        if (string.IsNullOrWhiteSpace(comment)) return EditorialVersionErrors.CommentRequired;
        State = VersionState.Draft;
        ReviewComment = comment.Trim();
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.InReview, VersionState.Draft, actor.UserId, ReviewComment, now));
        return Result.Success();
    }

    /// <summary>Redaktor cofa zatwierdzoną wersję do szkicu (jeszcze poprawka przed publikacją); komentarz trafia tylko do dziennika.</summary>
    public Result SendBackToDraft(EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (State != VersionState.Approved) return EditorialVersionErrors.InvalidTransition(State, VersionState.Draft);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        State = VersionState.Draft;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Approved, VersionState.Draft, actor.UserId, CommentText(comment), now));
        return Result.Success();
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

    /// <summary>Czy <paramref name="expectedRowVersion"/> klienta (<c>If-Match</c>) to bieżąca wersja wiersza.</summary>
    protected bool IsAt(byte[] expectedRowVersion) => RowVersion.AsSpan().SequenceEqual(expectedRowVersion);

    /// <summary>Komentarz do dziennika: obcięty, pusty to brak.</summary>
    protected static string? CommentText(string? comment) => string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
}
