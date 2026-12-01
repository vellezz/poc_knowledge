using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Workflow;
using Materials.Catalog.Domain.Model;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Materials.Shared.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Courses;

/// <summary>
/// Miękkie usunięcie kursu: opublikowane wersje przechodzą do <c>withdrawn</c> (z <c>CourseWithdrawn</c> na każdy język),
/// wersje niepublikowane zostają bez zmian. Całość w jednej transakcji; nic nie blokuje usunięcia kursu.
/// </summary>
public sealed class CourseDeletionService(CatalogDbContext db, TimeProvider clock)
{
    public async Task<Result<Done>> DeleteAsync(Guid courseId, string userId, CancellationToken ct)
    {
        try
        {
            return await RunAsync(courseId, userId, ct);
        }
        catch (Exception exception) when (SqlErrors.IsConcurrencyLoss(exception))
        {
            return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Kurs zmienił w międzyczasie ktoś inny. Spróbuj ponownie.");
        }
    }

    private async Task<Result<Done>> RunAsync(Guid courseId, string userId, CancellationToken ct)
    {
        var slug = await db.Courses.AsNoTracking().Where(c => c.Id == courseId).Select(c => c.Slug).SingleOrDefaultAsync(ct);
        if (slug is null)
        {
            return NotFound(courseId);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();

        // Zajęcie wiersza kursu na początku: czeka na trwające przejścia (trzymają blokadę współdzieloną),
        // a przejścia i zapisy zaczęte później widzą kurs jako usunięty.
        var claimed = await db.Courses.Where(c => c.Id == courseId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true).SetProperty(c => c.UpdatedAt, now), ct);
        if (claimed == 0)
        {
            return NotFound(courseId);
        }

        var published = await db.CourseVersions.Where(v => v.CourseId == courseId && v.State == VersionState.Published)
            .Select(v => new { v.Id, v.Language }).ToListAsync(ct);
        if (published.Count > 0)
        {
            var ids = published.Select(v => v.Id).ToList();
            var withdrawn = await db.CourseVersions.Where(v => ids.Contains(v.Id) && v.State == VersionState.Published)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, VersionState.Withdrawn), ct);
            if (withdrawn != published.Count)
            {
                return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Wersje kursu zmienił w międzyczasie ktoś inny. Spróbuj ponownie.");
            }

            foreach (var version in published.OrderBy(v => v.Language, StringComparer.Ordinal))
            {
                WorkflowLogs.Add(db, SubjectKind.Course, version.Id, VersionState.Published, VersionState.Withdrawn, userId, now, ContentDeletionService.DeletedComment);
                db.AddOutbox(CourseWorkflowSubject.Withdrawn(courseId, slug, version.Id, version.Language, now));
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Done.Value;
    }

    private static Failure NotFound(Guid courseId) => Failure.NotFound($"Kurs {courseId} nie istnieje.");
}
