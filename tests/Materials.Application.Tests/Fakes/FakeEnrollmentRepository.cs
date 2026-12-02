using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeEnrollmentRepository : IEnrollmentRepository
{
    public PendingList<Enrollment> Store { get; } = new();

    public List<Enrollment> Items => Store.Items;

    public Task<Enrollment?> FindAsync(UserId userId, Guid courseId, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(e => e.UserId == userId && e.CourseId == courseId));

    public Enrollment Add(Enrollment enrollment)
    {
        Store.Add(enrollment);
        return enrollment;
    }

    public Task<IReadOnlyList<Enrollment>> OpenOfUserAsync(UserId userId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<Enrollment>>([.. Items.Where(e => e.UserId == userId && e.CompletedAt is null)]);
}
