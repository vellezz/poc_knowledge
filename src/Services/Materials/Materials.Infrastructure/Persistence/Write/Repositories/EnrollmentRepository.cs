using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class EnrollmentRepository(MaterialsWriteDbContext db) : IEnrollmentRepository
{
    public Task<Enrollment?> FindAsync(UserId userId, Guid courseId, CancellationToken ct)
        => db.Enrollments.SingleOrDefaultAsync(e => e.UserId == userId && e.CourseId == courseId, ct);

    public Enrollment Add(Enrollment enrollment) => db.Enrollments.Add(enrollment).Entity;

    public async Task<IReadOnlyList<Enrollment>> OpenOfUserAsync(UserId userId, CancellationToken ct)
        => await db.Enrollments.Where(e => e.UserId == userId && e.CompletedAt == null).OrderBy(e => e.CourseId).ToListAsync(ct);
}
