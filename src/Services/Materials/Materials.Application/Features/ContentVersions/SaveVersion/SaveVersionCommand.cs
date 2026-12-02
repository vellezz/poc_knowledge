using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record SaveVersionCommand(Guid VersionId, byte[] RowVersion, SaveVersionInput Input) : ICommand;
