using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.SendVersionBackToDraft;

public sealed record SendVersionBackToDraft(Guid VersionId, string? Comment) : ICommand;
