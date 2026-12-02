using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;

namespace Materials.Domain.CourseVersions;

/// <summary>
/// Wersja kursu w linii języka: opis, experience, tagi i moduły z lekcjami (materiałami wskazanymi identyfikatorem).
/// Szkic zmienia <see cref="Revise"/> (moduły dopasowywane po pozycji, lekcje w module po materiale); stan zmieniają
/// operacje obiegu (<see cref="EditorialVersion{TId}"/>), <see cref="Publish"/> i <see cref="Withdraw"/>. Szkic może nie
/// mieć modułów ani lekcji — to sprawdza dopiero publikacja.
/// </summary>
public sealed class CourseVersion : EditorialVersion<CourseVersionId>
{
    public const int MaxModules = 50;

    /// <summary>Limit lekcji w całym kursie.</summary>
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

    /// <summary>Materiały wskazane przez lekcje wszystkich modułów (bez powtórzeń).</summary>
    public IReadOnlyList<Guid> LessonContentIds => [.. _modules.SelectMany(m => m.Lessons).Select(l => l.ContentId.Value).Distinct()];

    protected override SubjectKind Subject => SubjectKind.Course;

    /// <summary>
    /// Nowy szkic kursu (wywołuje <see cref="Course.StartVersion"/>): pusty albo kopia <paramref name="source"/>: opis bez
    /// <c>IsMajorChange</c>, experience, tagi, moduły i lekcje na tych samych pozycjach (lekcje kopii dostają nowe
    /// identyfikatory). Kopia w innym języku jest tłumaczeniem.
    /// </summary>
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

    /// <summary>
    /// Zapis szkicu. Experience i tagi są zastępowane w całości. Moduły są dopasowywane po pozycji, a lekcje w module po
    /// materiale: lekcja, która zostaje w tym samym module, zachowuje identyfikator; lekcja przeniesiona do innego modułu
    /// albo dodana na nowo dostaje nowy. Zapis szkicu odświeża też czas zmiany kursu.
    /// </summary>
    /// <param name="expectedRowVersion">Wersja wiersza, którą widział klient (<c>If-Match</c>).</param>
    /// <param name="unknownCodes">Kody i lekcje wskazane przez zapis, których nie ma (pozycje listy błędów 422).</param>
    public Result Revise(
        Course course, EditorialActor actor, byte[] expectedRowVersion, CourseRevision revision, IReadOnlyList<ValidationError> unknownCodes,
        DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (State != VersionState.Draft) return EditorialVersionErrors.NotEditable;
        if (!IsAt(expectedRowVersion)) return EditorialVersionErrors.StaleDraft;
        if (unknownCodes.Count > 0) return CourseVersionErrors.InvalidDraft(unknownCodes);
        Describe(revision.Title, revision.Summary, revision.DurationSec, revision.Level, revision.AgeBand, revision.ReviewDueAt, revision.IsMajorChange);
        _experiences.Clear();
        _experiences.AddRange(revision.Experiences.Select(code => new CourseExperience(code)));
        _tags.Clear();
        _tags.AddRange(revision.Tags.Select(code => new CourseTag(code)));
        ReviseModules(revision.Modules);
        course.RecordDraftChange(now);
        return Result.Success();
    }

    /// <summary>
    /// Redaktor publikuje zatwierdzoną wersję. Odmowy w kolejności: stan, uprawnienie, experience, lekcje w każdym module,
    /// lekcje bez opublikowanej wersji w języku kursu. Poprzednia opublikowana wersja linii schodzi do <c>withdrawn</c>
    /// (zastąpiona), a kurs zapisuje czas publikacji — jak przy materiale, to udokumentowany przypadek użycia zmieniający
    /// kilka agregatów naraz.
    /// </summary>
    /// <param name="publishedLessons">Materiały lekcji, które mają opublikowaną wersję w języku tej wersji.</param>
    public Result Publish(
        Course course, CourseVersion? currentPublication, EditorialActor actor, string? comment, IReadOnlySet<Guid> publishedLessons,
        DateTimeOffset now)
    {
        if (State != VersionState.Approved) return EditorialVersionErrors.InvalidTransition(State, VersionState.Published);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        if (_experiences.Count == 0) return CourseVersionErrors.ExperienceRequired;
        if (_modules.Count == 0 || _modules.Any(m => m.Lessons.Count == 0)) return CourseVersionErrors.LessonsRequired;
        if (UnpublishedLessons(publishedLessons) is { Count: > 0 } unpublished) return CourseVersionErrors.LessonsNotPublished(Language, unpublished);
        currentPublication?.WithdrawAsSuperseded(actor, now);
        State = VersionState.Published;
        PublishedAt = now;
        course.RecordPublication(now);
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Approved, VersionState.Published, actor.UserId, CommentText(comment), now));
        Raise(new CourseVersionPublished(
            CourseId, course.Slug, Id, Language,
            [.. _experiences.Select(e => e.Code)], [.. _tags.Select(t => t.Code)], IsMajorChange, now));
        return Result.Success();
    }

    /// <summary>Redaktor wycofuje opublikowaną wersję: kurs przestaje być dostępny w tym języku. Stan końcowy.</summary>
    public Result Withdraw(Course course, EditorialActor actor, string? comment, DateTimeOffset now)
    {
        if (State != VersionState.Published) return EditorialVersionErrors.InvalidTransition(State, VersionState.Withdrawn);
        if (!actor.Can(EditorialPermission.Publish)) return EditorialVersionErrors.PublishRequired;
        State = VersionState.Withdrawn;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Published, VersionState.Withdrawn, actor.UserId, CommentText(comment), now));
        Raise(new CourseVersionWithdrawn(CourseId, course.Slug, Id, Language, now));
        return Result.Success();
    }

    /// <summary>
    /// Powrót do szkicu w kontrakcie kursów (<c>to: draft</c>) to odrzucenie wersji w recenzji albo cofnięcie zatwierdzonej,
    /// zależnie od stanu, w którym jest wersja.
    /// </summary>
    public Result ReturnToDraft(EditorialActor actor, string? comment, DateTimeOffset now)
        => State == VersionState.InReview ? Reject(actor, comment, now) : SendBackToDraft(actor, comment, now);

    /// <summary>Opublikowana wersja schodzi razem z usuwanym kursem; dziennik i zdarzenie podnosi <see cref="Course.Delete"/>.</summary>
    internal void WithdrawWithDeletedCourse() => State = VersionState.Withdrawn;

    private void WithdrawAsSuperseded(EditorialActor publisher, DateTimeOffset now)
    {
        State = VersionState.Withdrawn;
        Raise(new VersionStateChanged(Subject, Id.Value, VersionState.Published, VersionState.Withdrawn, publisher.UserId, WorkflowComments.Superseded, now));
    }

    private List<Guid> UnpublishedLessons(IReadOnlySet<Guid> publishedLessons)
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
