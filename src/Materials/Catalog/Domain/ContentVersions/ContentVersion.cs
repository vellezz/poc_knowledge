using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.ContentVersions.Events;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>
/// Wersja materiału w linii języka: opis, próg ukończenia, treść z polami wyliczonymi, kolekcje (experience, tagi,
/// osoby, bibliografia, „co dalej”) oraz spisy odwołań i mediów liczone od nowa przy każdym zapisie. Szkic zmienia
/// <see cref="Revise"/>; stan zmieniają operacje obiegu nazwane intencją: <see cref="SubmitForReview"/>, <see cref="Approve"/>,
/// <see cref="Reject"/>, <see cref="SendBackToDraft"/>, <see cref="Publish"/> i <see cref="Withdraw"/>.
/// </summary>
public sealed class ContentVersion : EditorialVersion<ContentVersionId>
{
    public const int MinAppVersionMaxLength = 20;
    public const int LabelMaxLength = 300;
    public const int UrlMaxLength = 2000;
    public const int DoiMaxLength = 200;
    public const int SourceCodeMaxLength = CodeFormat.DefaultMaxLength;

    /// <summary>Limit liczby pozycji każdej listy komendy zapisu.</summary>
    public const int MaxItems = 100;

    private readonly List<VersionExperience> _experiences = [];
    private readonly List<VersionTag> _tags = [];
    private readonly List<VersionPerson> _people = [];
    private readonly List<VersionSource> _sources = [];
    private readonly List<VersionFollowUp> _followUps = [];
    private readonly List<VersionReference> _references = [];
    private readonly List<VersionMedia> _media = [];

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

    public Body Body { get; private set; } = null!;

    public string? MinAppVersion { get; private set; }

    public bool AllowOffline { get; private set; }

    public long? OfflineSizeBytes { get; private set; }

    public IReadOnlyCollection<VersionExperience> Experiences => _experiences;

    public IReadOnlyCollection<VersionTag> Tags => _tags;

    public IReadOnlyCollection<VersionPerson> People => _people;

    public IReadOnlyCollection<VersionSource> Sources => _sources;

    public IReadOnlyCollection<VersionFollowUp> FollowUps => _followUps;

    public IReadOnlyCollection<VersionReference> References => _references;

    public IReadOnlyCollection<VersionMedia> Media => _media;

    /// <summary>Warunek ukończenia: próg przewinięcia albo odwołanie wymagane do ukończenia.</summary>
    public bool HasCompletionCondition => Completion.Percent is not null || _references.Any(r => r.RequiredForCompletion);

    protected override SubjectKind Subject => SubjectKind.Content;

    /// <summary>W linii języka może być najwyżej jedna otwarta wersja (<see cref="EditorialWorkflow.OpenStates"/>).</summary>
    public static Failure OpenVersionExists(LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.OpenVersionExists, $"Materiał ma już otwartą wersję w języku '{language}'.");

    /// <summary>
    /// Nowy szkic w linii języka: pusty albo kopia <paramref name="source"/> (wersji tego samego materiału). Kopia w innym
    /// języku jest tłumaczeniem. Treść kopii przechodzi przez procesor; treść, której bieżący procesor już nie przyjmuje,
    /// jest kopiowana dosłownie razem ze spisami. Kody słownikowe kopii nie są sprawdzane: tłumacz poprawia je przed zapisem.
    /// </summary>
    public static ContentVersion StartDraft(
        ContentId contentId, LanguageCode language, VersionNo versionNo, ContentVersion? source, string userId, DateTimeOffset now)
    {
        var version = new ContentVersion(ContentVersionId.New(), contentId, language, versionNo);
        if (source is null)
        {
            version.Write(ContentRevision.Empty, MarkupProcessor.Process(string.Empty));
        }
        else
        {
            if (source.ContentId != contentId)
            {
                throw new ArgumentException($"Wersja {source.Id} nie należy do materiału {contentId}.", nameof(source));
            }

            var revision = ContentRevision.CopyOf(source);
            var markup = MarkupProcessor.Process(source.Body.Markdown);
            if (markup.IsValid)
            {
                version.Write(revision, markup);
            }
            else
            {
                version.WriteVerbatim(revision, source);
            }
        }

        version.StartedAsDraft(source?.SourceForCopyIn(language), userId, now);
        return version;
    }

    /// <summary>
    /// Zapis szkicu: zastępuje opis, treść z polami wyliczonymi i kolekcje, przelicza spis odwołań (z treści i „co dalej”,
    /// z wymaganiami do ukończenia) i spis mediów.
    /// </summary>
    /// <param name="markup">Wynik procesora dla nowej treści; musi być poprawny.</param>
    public void Revise(ContentRevision revision, MarkupResult markup)
    {
        RequireDraft();
        Write(revision, markup);
    }

    /// <summary>Autor oddaje szkic do recenzji. Uwaga z poprzedniej recenzji znika.</summary>
    public Result<Done> SubmitForReview(EditorialActor actor, string? comment, DateTimeOffset now)
        => Perform(EditorialWorkflow.Submission, actor, comment, now);

    /// <summary>Recenzent zatwierdza wersję w recenzji; od tej chwili można ją opublikować.</summary>
    public Result<Done> Approve(EditorialActor actor, string? comment, DateTimeOffset now)
        => Perform(EditorialWorkflow.Approval, actor, comment, now);

    /// <summary>
    /// Recenzent odrzuca wersję w recenzji: wraca do szkicu, a wymagany komentarz zostaje przy wersji jako uwaga recenzji
    /// dla autora.
    /// </summary>
    public Result<Done> Reject(EditorialActor actor, string? comment, DateTimeOffset now)
        => Perform(EditorialWorkflow.Rejection, actor, comment, now);

    /// <summary>Redaktor cofa zatwierdzoną wersję do szkicu; komentarz trafia tylko do dziennika obiegu.</summary>
    public Result<Done> SendBackToDraft(EditorialActor actor, string? comment, DateTimeOffset now)
        => Perform(EditorialWorkflow.SendBack, actor, comment, now);

    /// <summary>
    /// Redaktor publikuje zatwierdzoną wersję żywego materiału. Odmowy w kolejności: stan, uprawnienie i komentarz, potem
    /// blokady publikacji samej wersji (<see cref="ContentPublicationGuards.CheckVersion"/>: experience, warunek ukończenia,
    /// poprawna treść), na końcu odwołania, które przestały istnieć. Poprzednią opublikowaną wersję linii zdejmuje
    /// <see cref="ContentPublication"/>, bo to już inny agregat.
    /// </summary>
    /// <param name="brokenReferences">Kody wskazane przez wersję, których już nie ma (<see cref="BrokenReferences"/>).</param>
    public Result<Done> Publish(
        Content content, EditorialActor actor, string? comment, IReadOnlyList<ValidationError> brokenReferences, DateTimeOffset now)
    {
        RequireOwn(content);
        if (content.IsDeleted)
        {
            return NotFound(Id);
        }

        var step = EditorialWorkflow.Publication.Authorize(State, actor, comment);
        if (!step.IsSuccess)
        {
            return step.Failure!;
        }

        if (ContentPublicationGuards.CheckVersion(this) is { IsSuccess: false } blocked)
        {
            return blocked.Failure!;
        }

        if (ContentPublicationGuards.CheckReferences(brokenReferences) is { IsSuccess: false } broken)
        {
            return broken.Failure!;
        }

        ApplyStep(step.Value, [], now);
        Raise(new ContentVersionPublished(
            ContentId, content.Slug.Value, content.Type, Id, Language.Value,
            [.. _experiences.Select(e => e.Code)], [.. _tags.Select(t => t.Code)], IsMajorChange, now));
        return Done.Value;
    }

    /// <summary>Redaktor wycofuje opublikowaną wersję: materiał przestaje być dostępny w tym języku. Stan końcowy.</summary>
    public Result<Done> Withdraw(Content content, EditorialActor actor, string? comment, DateTimeOffset now)
    {
        RequireOwn(content);
        var withdrawn = Perform(EditorialWorkflow.Withdrawal, actor, comment, now);
        if (withdrawn.IsSuccess)
        {
            Raise(new ContentVersionWithdrawn(ContentId, content.Slug.Value, Id, Language.Value, now));
        }

        return withdrawn;
    }

    /// <summary>
    /// Publikacja <paramref name="successor"/> w tej samej linii zdejmuje tę opublikowaną wersję. Materiał pozostaje dostępny
    /// (w nowej wersji), więc zdarzenie wycofania nie powstaje — tylko wpis dziennika z komentarzem „superseded”.
    /// </summary>
    public void SupersededBy(ContentVersion successor, EditorialActor publisher, DateTimeOffset now)
    {
        if (successor.Id == Id || successor.ContentId != ContentId || successor.Language != Language)
        {
            throw new ArgumentException($"Wersja {successor.Id} nie jest inną wersją linii wersji {Id}.", nameof(successor));
        }

        Supersede(publisher.UserId, now);
    }

    /// <summary>Wersja nie istnieje — także wtedy, gdy jej materiał został usunięty.</summary>
    public static Failure NotFound(ContentVersionId id) => Failure.NotFound($"Wersja {id.Value} nie istnieje.");

    private void RequireOwn(Content content)
    {
        if (content.Id != ContentId)
        {
            throw new ArgumentException($"Materiał {content.Id} nie jest rodzicem wersji {Id}.", nameof(content));
        }
    }

    private void Write(ContentRevision revision, MarkupResult markup)
    {
        Body = Body.From(markup);
        WriteFields(revision);
        Replace(_references, ReferenceList.Build(markup.References, revision.FollowUps, revision.RequiredQuizIds));
        Replace(_media, markup.MediaCodes
            .Select(code => ExternalId.TryParse(code, out var id) ? id : throw new InvalidOperationException($"Niepoprawny kod medium '{code}' w poprawnej treści."))
            .Distinct()
            .Select(id => new VersionMedia(id)));
    }

    private void WriteVerbatim(ContentRevision revision, ContentVersion source)
    {
        Body = source.Body.Copy();
        WriteFields(revision);
        Replace(_references, source._references.Select(r => r.Copy()));
        Replace(_media, source._media.Select(m => new VersionMedia(m.MediaId)));
    }

    private void WriteFields(ContentRevision revision)
    {
        Describe(revision.Title, revision.Summary, revision.DurationSec, revision.Level, revision.AgeBand, revision.ReviewDueAt, revision.IsMajorChange);
        Completion = revision.Completion;
        MinAppVersion = revision.MinAppVersion;
        AllowOffline = revision.AllowOffline;
        OfflineSizeBytes = revision.OfflineSizeBytes;

        Replace(_experiences, revision.Experiences.Select(code => new VersionExperience(code)));
        Replace(_tags, revision.Tags.Select(code => new VersionTag(code)));
        Replace(_people, revision.Persons.Select((p, i) => new VersionPerson(p.Code, p.Role, i)));
        Replace(_sources, revision.Sources.Select((s, i) => new VersionSource(s, i)));
        Replace(_followUps, revision.FollowUps.Select((f, i) => new VersionFollowUp(f, i)));
    }

    /// <summary>Kolekcje są zastępowane w całości (usunięte wiersze znikają, nowe są dopisywane).</summary>
    private static void Replace<T>(List<T> collection, IEnumerable<T> items)
    {
        var replacement = items.ToList();
        collection.Clear();
        collection.AddRange(replacement);
    }
}
