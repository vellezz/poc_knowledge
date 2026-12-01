using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Workflow.Events;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Workflow;

/// <summary>
/// Wersja objęta obiegiem redakcyjnym (materiał albo kurs) w linii języka rodzica: opis, stan obiegu i jego skutki
/// (<c>PublishedAt</c>, komentarz recenzji), źródło tłumaczenia. Zmiany stanu przechodzą przez tabelę
/// <see cref="EditorialWorkflow"/> i podnoszą <see cref="VersionStateChanged"/>.
/// </summary>
public abstract class EditorialVersion<TId> : AggregateRoot<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId
{
    public const int TitleMaxLength = 300;

    /// <summary>Limit krótkich kodów opisu: <c>Level</c>, <c>AgeBand</c> (D12).</summary>
    public const int ShortCodeMaxLength = 32;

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

    public int? DurationSec { get; private set; }

    public string? Level { get; private set; }

    public string? AgeBand { get; private set; }

    public string? ReviewComment { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public DateOnly? ReviewDueAt { get; private set; }

    /// <summary>Zmiana istotna: opisuje zmianę wprowadzoną tą wersją (nie przechodzi na kopię).</summary>
    public bool IsMajorChange { get; private set; }

    /// <summary>Wersja, z której powstało tłumaczenie (D7).</summary>
    public TId? SourceVersionId { get; private set; }

    /// <summary>Znacznik współbieżności wiersza (klient odsyła go w <c>If-Match</c>).</summary>
    public byte[] RowVersion { get; private set; } = [];

    protected abstract SubjectKind Subject { get; }

    public bool IsEditable => State == EditorialWorkflow.EditableState;

    /// <summary>Edytować można tylko szkic.</summary>
    public Result<Done> EnsureEditable()
        => IsEditable
            ? Done.Value
            : Failure.Conflict(CatalogErrorCodes.VersionNotEditable, "Edytować można tylko szkic.");

    /// <summary>
    /// Źródło tłumaczenia kopii tej wersji w języku <paramref name="language"/>: kopia w tym samym języku pozostaje
    /// tłumaczeniem tego samego źródła, w innym — źródłem jest ta wersja.
    /// </summary>
    public TId? SourceForCopyIn(LanguageCode language) => Language == language ? SourceVersionId : Id;

    /// <summary>Czy wykonawca może przenieść wersję do stanu <paramref name="to"/> (tabela, uprawnienie, komentarz).</summary>
    public Result<WorkflowStep> PlanTransition(VersionState to, EditorialActor actor, string? comment)
        => EditorialWorkflow.Plan(State, to, actor, comment);

    protected void StartedAsDraft(TId? sourceVersionId, string userId, DateTimeOffset now)
    {
        SourceVersionId = sourceVersionId;
        Raise(new VersionStateChanged(Subject, Id.Value, null, VersionState.Draft, userId, null, now));
    }

    protected void Describe(
        string title, string? summary, int? durationSec, string? level, string? ageBand, DateOnly? reviewDueAt, bool isMajorChange)
    {
        RequireDraft();
        Title = title;
        Summary = summary;
        DurationSec = durationSec;
        Level = level;
        AgeBand = ageBand;
        ReviewDueAt = reviewDueAt;
        IsMajorChange = isMajorChange;
    }

    /// <summary>
    /// Skutki dopuszczonego przejścia: stan, <c>PublishedAt</c> przy publikacji, komentarz recenzji ustawiany przy
    /// odrzuceniu i czyszczony przy wysłaniu do recenzji; wpis do dziennika. Przy publikacji najpierw wpisy zastąpionych wersji linii.
    /// </summary>
    protected void ApplyStep(WorkflowStep step, IReadOnlyCollection<TId> superseded, DateTimeOffset now)
    {
        if (step.From != State)
        {
            throw new InvalidOperationException($"Przejście z {step.From} zaplanowano dla innego stanu niż bieżący ({State}).");
        }

        if (superseded.Count > 0 && step.To != VersionState.Published)
        {
            throw new InvalidOperationException("Zastąpienie poprzedniej wersji towarzyszy tylko publikacji.");
        }

        foreach (var peer in superseded)
        {
            Raise(new VersionStateChanged(Subject, peer.Value, EditorialWorkflow.Withdrawal.From, EditorialWorkflow.Withdrawal.To, step.Actor.UserId, WorkflowComments.Superseded, now));
        }

        State = step.To;
        if (step.Transition.StampsPublication)
        {
            PublishedAt = now;
        }

        if (step.Transition.ReviewComment != ReviewCommentChange.Keep)
        {
            ReviewComment = step.NewReviewComment;
        }

        Raise(new VersionStateChanged(Subject, Id.Value, step.From, step.To, step.Actor.UserId, step.Comment, now));
    }

    /// <summary>
    /// Wykonuje przejście nazwane intencją, jeśli <paramref name="actor"/> może je teraz wykonać
    /// (<see cref="WorkflowTransition.Authorize"/>): zmienia stan z jego skutkami i podnosi <see cref="VersionStateChanged"/>.
    /// </summary>
    protected Result<Done> Perform(WorkflowTransition transition, EditorialActor actor, string? comment, DateTimeOffset now)
    {
        var step = transition.Authorize(State, actor, comment);
        if (!step.IsSuccess)
        {
            return step.Failure!;
        }

        ApplyStep(step.Value, [], now);
        return Done.Value;
    }

    /// <summary>
    /// Nowsza publikacja w tej samej linii zdejmuje tę opublikowaną wersję: przechodzi do <c>withdrawn</c> z komentarzem
    /// <see cref="WorkflowComments.Superseded"/> w dzienniku, w imieniu publikującego.
    /// </summary>
    protected void Supersede(string userId, DateTimeOffset now)
    {
        var withdrawal = EditorialWorkflow.Withdrawal;
        if (State != withdrawal.From)
        {
            throw new InvalidOperationException($"Zastąpić można tylko opublikowaną wersję; wersja {Id} jest w stanie {State}.");
        }

        State = withdrawal.To;
        Raise(new VersionStateChanged(Subject, Id.Value, withdrawal.From, withdrawal.To, userId, WorkflowComments.Superseded, now));
    }

    protected void RequireDraft()
    {
        if (!IsEditable)
        {
            throw new InvalidOperationException($"Wersja {Id} nie jest szkicem; zmienić można tylko szkic.");
        }
    }
}
