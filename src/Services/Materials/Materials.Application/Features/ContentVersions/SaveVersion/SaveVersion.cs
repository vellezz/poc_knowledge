using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record SaveVersion(Guid VersionId, byte[] RowVersion, SaveVersionCommand Command) : ICommand;
