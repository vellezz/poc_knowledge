using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.CourseVersions.Events;
using Materials.Catalog.Domain.Workflow;
using Materials.Catalog.Domain.Workflow.Events;
using Materials.Shared.Domain;
using VersionState = Materials.Catalog.Domain.Common.VersionState;
using SubjectKind = Materials.Catalog.Domain.Common.SubjectKind;

namespace Materials.Catalog.Domain.Courses;

/// <summary>
/// Kurs: tożsamość, slug (unikalny także wśród usuniętych) i miękkie usunięcie. Wersje w liniach języków są osobnymi
/// agregatami (<see cref="CourseVersion"/>).
/// </summary>
public sealed class Course : AggregateRoot<CourseId>
{
    private Course()
    {
    }

    private Course(CourseId id, Slug slug, DateTimeOffset now)
        : base(id)
    {
        Slug = slug;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Slug Slug { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public static Course Create(Slug slug, DateTimeOffset now) => new(CourseId.New(), slug, now);

    public static Failure SlugTaken(Slug slug) => Failure.Conflict(CatalogErrorCodes.SlugTaken, $"Slug '{slug}' jest już zajęty.");

    /// <summary>Miękkie usunięcie; nic go nie blokuje. Opublikowane wersje zdejmuje potem <see cref="RecordWithdrawnOnDeletion"/>.</summary>
    public void Delete(DateTimeOffset now)
    {
        IsDeleted = true;
        UpdatedAt = now;
    }

    /// <summary>
    /// Opublikowane wersje usuwanego kursu przeszły do <c>withdrawn</c>: wpis dziennika i <c>CourseWithdrawn</c>
    /// dla każdego języka, w kolejności języków.
    /// </summary>
    public void RecordWithdrawnOnDeletion(IReadOnlyCollection<PublishedVersion<CourseVersionId>> withdrawn, string userId, DateTimeOffset now)
    {
        if (!IsDeleted)
        {
            throw new InvalidOperationException($"Kurs {Id} nie jest usunięty.");
        }

        foreach (var version in withdrawn.OrderBy(v => v.Language.Value, StringComparer.Ordinal))
        {
            Raise(new VersionStateChanged(SubjectKind.Course, version.Id.Value, EditorialWorkflow.Withdrawal.From, EditorialWorkflow.Withdrawal.To, userId, WorkflowComments.Deleted, now));
            Raise(new CourseVersionWithdrawn(Id, Slug.Value, version.Id, version.Language.Value, now));
        }
    }
}
