using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Editorial;

public abstract record TransitionCommand(Guid VersionId, string? Action, string? Comment) : ICommand<Result<WrittenVersion>>;
