using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks.Pipeline;

public interface ICommandHandler<in TCommand> : ICommandHandler<TCommand, Result>
    where TCommand : ICommand;
