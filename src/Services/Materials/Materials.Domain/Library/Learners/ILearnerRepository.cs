using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Learners;

public interface ILearnerRepository
{
    /// <summary>
    /// Wiersz szeregujący użytkownika do dotknięcia (<see cref="Learner.Touch"/>): istniejący albo nowy, dodany do jednostki pracy.
    /// Czytany jako pierwszy w komendzie — fakty o ukończeniu czyta się po nim.
    /// </summary>
    Task<Learner> GetForUpdateAsync(UserId userId, CancellationToken ct);
}
