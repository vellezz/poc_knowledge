using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.SendVersionBackToDraft;

public sealed record SendVersionBackToDraftCommand(Guid VersionId, string? Comment) : ICommand;
