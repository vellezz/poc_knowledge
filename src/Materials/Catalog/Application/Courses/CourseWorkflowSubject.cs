using System.Linq.Expressions;
using Materials.Catalog.Application.Workflow;
using Materials.Catalog.Domain.Model;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Contracts;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Courses;

/// <summary>Obieg wersji kursu: odczyty, guardy z <see cref="CoursePublishGuards"/> i zdarzenia <c>CoursePublished</c>/<c>CourseWithdrawn</c>.</summary>
internal sealed class CourseWorkflowSubject(CatalogDbContext db) : WorkflowSubjectBase<CourseVersion>(db.CourseVersions)
{
    public override SubjectKind Kind => SubjectKind.Course;

    protected override Expression<Func<CourseVersion, bool>> InLine(Guid parentId, string language)
        => v => v.CourseId == parentId && v.Language == language;

    /// <summary>
    /// Dwa osobne odczyty (wersja, potem żywy rodzic), bez złączenia: odczyt wersji nie trzyma blokady, gdy czeka na wiersz
    /// rodzica zajęty przez zapis szkicu (rodzic -> wersja), więc nie może z nim wejść w zakleszczenie.
    /// </summary>
    public override async Task<WorkflowHead?> FindAsync(Guid versionId, CancellationToken ct)
    {
        var version = await db.CourseVersions.AsNoTracking().Where(v => v.Id == versionId)
            .Select(v => new { v.CourseId, v.Language, v.State }).SingleOrDefaultAsync(ct);
        if (version is null)
        {
            return null;
        }

        var slug = await db.Courses.AsNoTracking().Where(c => c.Id == version.CourseId && !c.IsDeleted)
            .Select(c => c.Slug).SingleOrDefaultAsync(ct);
        return slug is null ? null : new WorkflowHead(versionId, version.CourseId, version.Language, version.State, slug);
    }

    public override async Task<Result<PublishSnapshot>> PrepareToPublishAsync(WorkflowHead head, CancellationToken ct)
    {
        var full = await db.CourseVersions.AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery()
            .SingleOrDefaultAsync(v => v.Id == head.Id && !v.Course.IsDeleted, ct);
        if (full is null)
        {
            return Failure.NotFound($"Wersja {head.Id} nie istnieje.");
        }

        if (full.State == VersionState.Approved && await CoursePublishGuards.CheckAsync(db, full, ct) is { } blocked)
        {
            return blocked;
        }

        return new PublishSnapshot(full.RowVersion, at => new CoursePublished(
            Guid.NewGuid(), at, head.ParentId, head.Slug, full.Id, full.Language,
            [.. full.Experiences.Select(e => e.ExperienceCode).Order(StringComparer.Ordinal)],
            [.. full.Tags.Select(t => t.TagCode).Order(StringComparer.Ordinal)],
            full.IsMajorChange));
    }

    public override async Task<bool> LockParentAsync(Guid parentId, CancellationToken ct)
        => (await db.Database
            .SqlQuery<int>($"SELECT 1 AS [Value] FROM [catalog].[courx_course] WITH (HOLDLOCK) WHERE [courx_id] = {parentId} AND [courx_is_deleted] = 0")
            .ToListAsync(ct)).Count > 0;

    public override object WithdrawnEvent(WorkflowHead head, DateTimeOffset now) => Withdrawn(head.ParentId, head.Slug, head.Id, head.Language, now);

    public static CourseWithdrawn Withdrawn(Guid courseId, string slug, Guid versionId, string language, DateTimeOffset at)
        => new(Guid.NewGuid(), at, courseId, slug, versionId, language);
}
