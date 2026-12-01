using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.ContentVersions.Events;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Workflow;
using Materials.Catalog.Domain.Workflow.Events;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Contents;

/// <summary>
/// Materiał: tożsamość, slug (unikalny także wśród usuniętych), typ i miękkie usunięcie. Wersje w liniach języków są
/// osobnymi agregatami (<see cref="ContentVersion"/>), wskazującymi materiał identyfikatorem.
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

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public static Content Create(Slug slug, ContentType type, DateTimeOffset now) => new(ContentId.New(), slug, type, now);

    public static Failure SlugTaken(Slug slug) => Failure.Conflict(CatalogErrorCodes.SlugTaken, $"Slug '{slug}' jest już zajęty.");

    /// <summary>
    /// Miękkie usunięcie (D11): blokowane, dopóki quiz sprawdza materiał albo materiał jest lekcją w żywym kursie
    /// (w tej kolejności sprawdzeń). Opublikowane wersje zdejmuje potem <see cref="RecordWithdrawnOnDeletion"/>.
    /// </summary>
    public Result<Done> Delete(ContentUsage usage, DateTimeOffset now)
    {
        if (usage.CheckingQuizIds.Count > 0)
        {
            return Failure.Conflict(CatalogErrorCodes.QuizReferenceExists,
                "Materiał sprawdza quiz. Usuń najpierw quiz (albo odwołanie do niego).",
                "codes", usage.CheckingQuizIds.Select(ExternalId.Format).Order(StringComparer.Ordinal).ToList());
        }

        if (usage.LiveCourseIds.Count > 0)
        {
            return Failure.Conflict(CatalogErrorCodes.UsedInCourse,
                "Materiał jest lekcją w kursie. Usuń najpierw lekcję z kursu.",
                "courseIds", usage.LiveCourseIds.Order().ToList());
        }

        IsDeleted = true;
        UpdatedAt = now;
        return Done.Value;
    }

    /// <summary>
    /// Opublikowane wersje usuwanego materiału przeszły do <c>withdrawn</c>: wpis dziennika i <c>ContentWithdrawn</c>
    /// dla każdego języka, w kolejności języków.
    /// </summary>
    public void RecordWithdrawnOnDeletion(IReadOnlyCollection<PublishedVersion<ContentVersionId>> withdrawn, string userId, DateTimeOffset now)
    {
        if (!IsDeleted)
        {
            throw new InvalidOperationException($"Materiał {Id} nie jest usunięty.");
        }

        foreach (var version in withdrawn.OrderBy(v => v.Language.Value, StringComparer.Ordinal))
        {
            Raise(new VersionStateChanged(SubjectKind.Content, version.Id.Value, EditorialWorkflow.Withdrawal.From, EditorialWorkflow.Withdrawal.To, userId, WorkflowComments.Deleted, now));
            Raise(new ContentVersionWithdrawn(Id, Slug.Value, version.Id, version.Language.Value, now));
        }
    }
}
