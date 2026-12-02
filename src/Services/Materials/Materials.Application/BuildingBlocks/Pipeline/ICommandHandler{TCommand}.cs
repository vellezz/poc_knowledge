using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>Handler komendy bez wartości wyniku (<see cref="ICommand"/>).</summary>
public interface ICommandHandler<in TCommand> : ICommandHandler<TCommand, Result>
    where TCommand : ICommand;
