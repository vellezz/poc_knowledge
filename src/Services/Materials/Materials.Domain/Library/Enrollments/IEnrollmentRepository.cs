using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Enrollments;

public interface IEnrollmentRepository
{
    /// <summary>Zapis użytkownika na kurs albo <c>null</c>.</summary>
    Task<Enrollment?> FindAsync(UserId userId, Guid courseId, CancellationToken ct);

    /// <summary>Dodaje nowy zapis i go zwraca.</summary>
    Enrollment Add(Enrollment enrollment);

    /// <summary>Nieukończone zapisy użytkownika.</summary>
    Task<IReadOnlyList<Enrollment>> OpenOfUserAsync(UserId userId, CancellationToken ct);
}
