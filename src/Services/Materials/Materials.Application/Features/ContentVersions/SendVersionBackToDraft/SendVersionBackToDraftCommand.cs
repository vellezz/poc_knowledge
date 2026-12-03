using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SendVersionBackToDraft;

public sealed record SendVersionBackToDraftCommand(Guid VersionId, string? Comment) : ICommand<Result<WrittenVersion>>;
