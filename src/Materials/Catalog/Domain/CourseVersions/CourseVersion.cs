using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.CourseVersions.Events;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Domain;
using VersionState = Materials.Catalog.Domain.Common.VersionState;
using SubjectKind = Materials.Catalog.Domain.Common.SubjectKind;

namespace Materials.Catalog.Domain.CourseVersions;

/// <summary>
/// Wersja kursu w linii języka: opis, experience, tagi i moduły z lekcjami (materiałami wskazanymi identyfikatorem).
/// Szkic zmienia <see cref="Revise"/> (moduły dopasowywane po pozycji, lekcje w module po materiale); stan zmienia obieg.
/// Szkic może nie mieć modułów ani lekcji — to sprawdza dopiero publikacja.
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

    protected override SubjectKind Subject => SubjectKind.Course;

    /// <summary>W linii języka może być najwyżej jedna otwarta wersja (<see cref="EditorialWorkflow.OpenStates"/>).</summary>
    public static Failure OpenVersionExists(LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.OpenVersionExists, $"Kurs ma już otwartą wersję w języku '{language}'.");

    /// <summary>
    /// Nowy szkic w linii języka: pusty albo kopia <paramref name="source"/> (wersji tego samego kursu): opis bez
    /// <c>IsMajorChange</c>, experience, tagi, moduły i lekcje na tych samych pozycjach (lekcje kopii dostają nowe
    /// identyfikatory). Kopia w innym języku jest tłumaczeniem.
    /// </summary>
    public static CourseVersion StartDraft(
        CourseId courseId, LanguageCode language, VersionNo versionNo, CourseVersion? source, string userId, DateTimeOffset now)
    {
        var version = new CourseVersion(CourseVersionId.New(), courseId, language, versionNo);
        if (source is not null)
        {
            if (source.CourseId != courseId)
            {
                throw new ArgumentException($"Wersja {source.Id} nie należy do kursu {courseId}.", nameof(source));
            }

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
    /// albo dodana na nowo dostaje nowy.
    /// </summary>
    public void Revise(CourseRevision revision)
    {
        Describe(revision.Title, revision.Summary, revision.DurationSec, revision.Level, revision.AgeBand, revision.ReviewDueAt, revision.IsMajorChange);

        _experiences.Clear();
        _experiences.AddRange(revision.Experiences.Select(code => new CourseExperience(code)));
        _tags.Clear();
        _tags.AddRange(revision.Tags.Select(code => new CourseTag(code)));

        var existing = _modules.OrderBy(m => m.Order).ToList();
        for (var i = 0; i < revision.Modules.Count; i++)
        {
            var plan = revision.Modules[i];
            if (i < existing.Count)
            {
                existing[i].Revise(i, plan.Title, plan.Lessons);
            }
            else
            {
                var module = CourseModule.Create(i, plan.Title);
                module.Revise(i, plan.Title, plan.Lessons);
                _modules.Add(module);
            }
        }

        foreach (var removed in existing.Skip(revision.Modules.Count))
        {
            _modules.Remove(removed);
        }
    }

    /// <summary>
    /// Skutki przejścia dopuszczonego przez <see cref="EditorialVersion{TId}.PlanTransition"/> i wygranego w bazie:
    /// stan, dziennik (także zastąpionych wersji linii przy publikacji) i zdarzenia publikacji albo wycofania.
    /// </summary>
    public void ApplyTransition(WorkflowStep step, Course course, IReadOnlyCollection<CourseVersionId> superseded, DateTimeOffset now)
    {
        if (course.Id != CourseId)
        {
            throw new ArgumentException($"Kurs {course.Id} nie jest rodzicem wersji {Id}.", nameof(course));
        }

        ApplyStep(step, superseded, now);
        if (step.To == VersionState.Published)
        {
            Raise(new CourseVersionPublished(
                CourseId, course.Slug.Value, Id, Language.Value,
                [.. _experiences.Select(e => e.Code)], [.. _tags.Select(t => t.Code)], IsMajorChange, now));
        }
        else if (step.To == VersionState.Withdrawn)
        {
            Raise(new CourseVersionWithdrawn(CourseId, course.Slug.Value, Id, Language.Value, now));
        }
    }
}
