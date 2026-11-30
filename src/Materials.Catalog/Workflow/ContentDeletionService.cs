using Materials.Catalog.Common;
using Materials.Catalog.Entities;
using Materials.Markup;
using Materials.Shared.Outbox;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Workflow;

/// <summary>
/// Miękkie usunięcie materiału (D11): blokowane, dopóki quiz sprawdza materiał albo materiał jest lekcją w żywym
/// kursie. Inaczej opublikowane wersje przechodzą do <c>withdrawn</c> (z <c>ContentWithdrawn</c> na każdy język),
/// a wersje niepublikowane zostają bez zmian. Całość w jednej transakcji.
/// </summary>
public sealed class ContentDeletionService(CatalogDbContext db)
{
    public const string DeletedComment = "deleted";

    private static readonly VersionState[] LiveCourseStates =
        [VersionState.Draft, VersionState.InReview, VersionState.Approved, VersionState.Published];

    public async Task<Result<Done>> DeleteAsync(Guid contentId, string userId, CancellationToken ct)
    {
        try
        {
            return await RunAsync(contentId, userId, ct);
        }
        catch (Exception exception) when (SqlErrors.IsConcurrencyLoss(exception))
        {
            return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Materiał zmienił w międzyczasie ktoś inny. Spróbuj ponownie.");
        }
    }

    private async Task<Result<Done>> RunAsync(Guid contentId, string userId, CancellationToken ct)
    {
        var slug = await db.Contents.AsNoTracking().Where(c => c.Id == contentId).Select(c => c.Slug).SingleOrDefaultAsync(ct);
        if (slug is null)
        {
            return NotFound(contentId);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Czas bazy: UpdatedAt usuniętego materiału i WorkflowLog.At porównuje synchronizacja czytelnika (token = czas bazy).
        var now = await DatabaseClock.UtcNowAsync(db, ct);

        // Zajęcie wiersza materiału na początku: czeka na trwające przejścia (trzymają blokadę współdzieloną),
        // a przejścia i zapisy zaczęte później widzą materiał jako usunięty. Zwrot bez zatwierdzenia cofa zajęcie.
        var claimed = await db.Contents.Where(c => c.Id == contentId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true).SetProperty(c => c.UpdatedAt, now), ct);
        if (claimed == 0)
        {
            return NotFound(contentId);
        }

        var quizIds = await db.ContentVersionReferences.AsNoTracking()
            .Where(r => r.Version.ContentId == contentId && r.Version.State != VersionState.Withdrawn
                        && r.Kind == ReferenceKind.Quiz && r.Role == ReferenceRole.Checks && r.ExternalId != null)
            .Select(r => r.ExternalId!.Value).Distinct().ToListAsync(ct);
        if (quizIds.Count > 0)
        {
            return Failure.Conflict(CatalogErrors.QuizReferenceExists,
                "Materiał sprawdza quiz. Usuń najpierw quiz (albo odwołanie do niego).",
                "codes", quizIds.Select(ExternalId.Format).Order(StringComparer.Ordinal).ToList());
        }

        var courseIds = await db.Lessons.AsNoTracking()
            .Where(l => l.ContentId == contentId
                        && LiveCourseStates.Contains(l.CourseModule.CourseVersion.State)
                        && !l.CourseModule.CourseVersion.Course.IsDeleted)
            .Select(l => l.CourseModule.CourseVersion.CourseId).Distinct().ToListAsync(ct);
        if (courseIds.Count > 0)
        {
            return Failure.Conflict(CatalogErrors.UsedInCourse,
                "Materiał jest lekcją w kursie. Usuń najpierw lekcję z kursu.",
                "courseIds", courseIds.Order().ToList());
        }

        var published = await db.ContentVersions.Where(v => v.ContentId == contentId && v.State == VersionState.Published)
            .Select(v => new { v.Id, v.Language }).ToListAsync(ct);
        if (published.Count > 0)
        {
            var ids = published.Select(v => v.Id).ToList();
            var withdrawn = await db.ContentVersions.Where(v => ids.Contains(v.Id) && v.State == VersionState.Published)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, VersionState.Withdrawn), ct);
            if (withdrawn != published.Count)
            {
                return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Wersje materiału zmienił w międzyczasie ktoś inny. Spróbuj ponownie.");
            }

            foreach (var version in published.OrderBy(v => v.Language, StringComparer.Ordinal))
            {
                WorkflowLogs.Add(db, SubjectKind.Content, version.Id, VersionState.Published, VersionState.Withdrawn, userId, now, DeletedComment);
                db.AddOutbox(WorkflowEvents.Withdrawn(contentId, slug, version.Id, version.Language, now));
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Done.Value;
    }

    private static Failure NotFound(Guid contentId) => Failure.NotFound($"Materiał {contentId} nie istnieje.");
}
