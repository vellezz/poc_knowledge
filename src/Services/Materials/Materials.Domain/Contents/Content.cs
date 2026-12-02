using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;

namespace Materials.Domain.Contents;

/// <summary>
/// Materiał: tożsamość, slug (unikalny także wśród usuniętych), typ i miękkie usunięcie. Wersje w liniach języków są
/// osobnymi agregatami (<see cref="ContentVersion"/>), wskazującymi materiał identyfikatorem. Wiersz materiału rozstrzyga
/// wyścigi publikacji, zapisu szkicu i usunięcia: każda z tych operacji zmienia go, więc z dwóch równoległych wygrywa jedna.
/// </summary>
public sealed class Content : AggregateRoot<ContentId>
{
    private Content()
    {
    }

    private Content(ContentId id, Slug slug, ContentType type, DateTimeOffset now)
        : base(id)
    {
        Slug = slug;
        Type = type;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Slug Slug { get; private set; }

    public ContentType Type { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Ostatnia zmiana redakcyjna: utworzenie, nowa wersja, zapis szkicu, usunięcie.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Ostatnia publikacja którejkolwiek wersji materiału.</summary>
    public DateTimeOffset? LastPublishedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public static Content Create(Slug slug, ContentType type, DateTimeOffset now) => new(ContentId.New(), slug, type, now);

    /// <summary>
    /// Nowy szkic w linii języka: <c>VersionNo</c> o jeden większy od najwyższego w linii, pusty albo kopia
    /// <paramref name="source"/> (wersji tego materiału; kopia w innym języku jest tłumaczeniem). W linii może być najwyżej
    /// jedna otwarta wersja; wyścig dwóch utworzeń rozstrzyga indeks unikalny numeru wersji.
    /// </summary>
    /// <param name="body">Treść szkicu po przetworzeniu: pusta albo treść źródła.</param>
    public Result<ContentVersion> StartVersion(
        LanguageCode language, VersionLine line, ContentVersion? source, MarkupResult body, EditorialActor actor, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Write)) return EditorialVersionErrors.WriteRequired;
        if (source is not null && source.ContentId != Id) return ContentVersionErrors.UnknownSourceVersion(source.Id.Value);
        if (line.HasOpenVersion) return ContentVersionErrors.OpenVersionExists(language);
        UpdatedAt = now;
        return ContentVersion.StartDraft(Id, language, VersionNo.After(line.HighestVersionNo), source, body, actor.UserId, now);
    }

    /// <summary>
    /// Miękkie usunięcie (D11): blokowane, dopóki quiz sprawdza materiał albo materiał jest lekcją w żywym kursie (w tej
    /// kolejności). Opublikowane wersje schodzą razem z materiałem: wpis dziennika i <c>ContentWithdrawn</c> dla każdego
    /// języka, w kolejności języków; wersje nieopublikowane zostają bez zmian.
    /// </summary>
    public Result Delete(EditorialActor actor, ContentUsage usage, IReadOnlyList<ContentVersion> publishedVersions, DateTimeOffset now)
    {
        if (!actor.Can(EditorialPermission.Delete)) return EditorialVersionErrors.DeleteRequired;
        if (usage.CheckingQuizIds.Count > 0) return ContentErrors.CheckedByQuiz(usage.CheckingQuizIds);
        if (usage.LiveCourseIds.Count > 0) return ContentErrors.UsedInCourse(usage.LiveCourseIds);
        IsDeleted = true;
        UpdatedAt = now;
        foreach (var version in publishedVersions.OrderBy(v => v.Language.Value, StringComparer.Ordinal))
        {
            version.WithdrawWithDeletedContent();
            Raise(new VersionStateChanged(SubjectKind.Content, version.Id.Value, VersionState.Published, VersionState.Withdrawn, actor.UserId, WorkflowComments.Deleted, now));
            Raise(new ContentVersionWithdrawn(Id, Slug, version.Id, version.Language, now));
        }

        return Result.Success();
    }

    /// <summary>Zapis szkicu którejś wersji jest zmianą redakcyjną materiału.</summary>
    internal void RecordDraftChange(DateTimeOffset now) => UpdatedAt = now;

    /// <summary>Publikacja wersji jest możliwa tylko dla żywego materiału; zapis tego faktu rozstrzyga wyścig z usunięciem.</summary>
    internal void RecordPublication(DateTimeOffset now) => LastPublishedAt = now;
}
