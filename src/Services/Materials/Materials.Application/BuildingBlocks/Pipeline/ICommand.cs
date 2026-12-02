using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Komenda bez wartości wyniku: niesie wyłącznie intencję (użytkownik pochodzi z <c>ICurrentUser</c>, czas z <c>IClock</c>).
/// Wykonuje się w potoku Logging → Authorization → Validation → Transaction.
/// </summary>
public interface ICommand : ICommand<Result>;
