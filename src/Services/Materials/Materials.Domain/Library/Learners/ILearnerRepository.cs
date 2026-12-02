using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Learners;

public interface ILearnerRepository
{
    /// <summary>Uczestnik kursów (użytkownik) albo <c>null</c>.</summary>
    Task<Learner?> FindAsync(UserId userId, CancellationToken ct);

    /// <summary>Dodaje nowego uczestnika i go zwraca.</summary>
    Learner Add(Learner learner);
}
