using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Enrollments;

public interface IEnrollmentRepository
{
    /// <summary>Zapis użytkownika na kurs albo <c>null</c>.</summary>
    Task<Enrollment?> FindAsync(UserId userId, Guid courseId, CancellationToken ct);

    void Add(Enrollment enrollment);

    /// <summary>
    /// Nieukończone zapisy użytkownika — odczyt blokujący: zapis wstawiony, ale jeszcze niezatwierdzony przez równoległą
    /// transakcję jest czekany, a nie pomijany.
    /// </summary>
    Task<IReadOnlyList<Enrollment>> OpenOfUserAsync(UserId userId, CancellationToken ct);
}
