using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class EnrollmentRepository(MaterialsWriteDbContext db) : IEnrollmentRepository
{
    /// <summary>Zapis śledzony już w tej jednostce pracy (reakcja na jego własne zdarzenie) wraca bez zapytania.</summary>
    public async Task<Enrollment?> FindAsync(UserId userId, Guid courseId, CancellationToken ct)
        => db.Enrollments.Local.SingleOrDefault(e => e.UserId == userId && e.CourseId == courseId)
           ?? await db.Enrollments.SingleOrDefaultAsync(e => e.UserId == userId && e.CourseId == courseId, ct);

    public void Add(Enrollment enrollment) => db.Enrollments.Add(enrollment);

    public async Task<IReadOnlyList<Enrollment>> OpenOfUserAsync(UserId userId, CancellationToken ct)
        // READCOMMITTEDLOCK: zapis wstawiony przez niezatwierdzoną transakcję jest czekany, nie pomijany. FORCESEEK po indeksie
        // (użytkownik, kurs): skan małej tabeli czekałby na zapisy innych użytkowników.
        => await db.Enrollments
            .FromSql($"SELECT * FROM [materials].[enrol_enrollment] WITH (FORCESEEK, READCOMMITTEDLOCK) WHERE [enrol_user_id] = {userId.Value}")
            .Where(e => e.CompletedAt == null)
            .OrderBy(e => e.CourseId)
            .ToListAsync(ct);
}
