using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Learners;

public interface ILearnerRepository
{
    Task<Learner> GetForUpdateAsync(UserId userId, CancellationToken ct);
}
