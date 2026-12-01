using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Enrollments;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Infrastructure.Persistence.Repositories;

internal sealed class EnrollmentRepository(ActivityWriteDbContext db) : IEnrollmentRepository
{
    public Task<bool> HasOpenAsync(UserId userId, CancellationToken ct)
        => db.Enrollments.AnyAsync(e => e.UserId == userId && e.CompletedAt == null, ct);

    public async Task<IReadOnlyList<Enrollment>> LockOpenAsync(UserId userId, CancellationToken ct)
    {
        // UPDLOCK do końca transakcji, w porządku kursu; zapis wstawiony przez niezatwierdzoną transakcję jest czekany.
        // FORCESEEK: na małej tabeli (np. tuż po wdrożeniu) optymalizator wybrałby skan i blokował wiersze innych użytkowników.
        var open = await db.Enrollments
            .FromSql($"SELECT * FROM [activity].[enrol_enrollment] WITH (UPDLOCK, ROWLOCK, FORCESEEK) WHERE [enrol_user_id] = {userId.Value} AND [enrol_completed_at] IS NULL")
            .AsNoTracking()
            .OrderBy(e => e.CourseId)
            .ToListAsync(ct);
        open.ForEach(e => db.Enlist(e));
        return open;
    }

    public async Task<bool> AddOrMoveAsync(Enrollment enrollment, CancellationToken ct)
    {
        var userId = enrollment.UserId;
        var courseId = enrollment.CourseId;
        var courseVersionId = enrollment.CourseVersionId;
        var moved = await db.Enrollments
            .Where(e => e.UserId == userId && e.CourseId == courseId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.CourseVersionId, courseVersionId), ct);
        if (moved > 0)
            return false;

        db.Enrollments.Add(enrollment);
        return true;
    }

    public async Task<bool> TryCompleteAsync(Enrollment enrollment, DateTimeOffset at, CancellationToken ct)
    {
        var userId = enrollment.UserId;
        var courseId = enrollment.CourseId;
        var courseVersionId = enrollment.CourseVersionId;
        var updated = await db.Enrollments
            .Where(e => e.UserId == userId && e.CourseId == courseId && e.CourseVersionId == courseVersionId && e.CompletedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.CompletedAt, at), ct);

        // Zmiana jest już w bazie: śledzony (właśnie dodany) zapis nie może jej powtórzyć przy zapisie jednostki pracy.
        var entry = db.Entry(enrollment);
        if (entry.State != EntityState.Detached)
            entry.State = EntityState.Detached;
        db.Enlist(enrollment);
        return updated > 0;
    }

    public Task<Guid?> EnrolledVersionAsync(UserId userId, Guid courseId, CancellationToken ct)
        => db.Enrollments.AsNoTracking()
            .Where(e => e.UserId == userId && e.CourseId == courseId)
            .Select(e => (Guid?)e.CourseVersionId)
            .SingleOrDefaultAsync(ct);

    public Task SetLastLessonAsync(UserId userId, Guid courseId, Guid lessonId, CancellationToken ct)
        => db.Enrollments
            .Where(e => e.UserId == userId && e.CourseId == courseId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.LastLessonId, lessonId), ct);
}
