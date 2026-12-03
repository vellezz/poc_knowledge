using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Editorial;

public abstract record TransitionCommand(Guid VersionId, string? To, string? Comment) : ICommand<Result<WrittenVersion>>;
