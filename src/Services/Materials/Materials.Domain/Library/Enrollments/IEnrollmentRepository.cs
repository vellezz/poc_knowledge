using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Enrollments;

public interface IEnrollmentRepository
{
    Task<Enrollment?> FindAsync(UserId userId, Guid courseId, CancellationToken ct);

    void Add(Enrollment enrollment);

    Task<IReadOnlyList<Enrollment>> OpenOfUserAsync(UserId userId, CancellationToken ct);
}
