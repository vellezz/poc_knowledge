using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record SaveVersionCommand(Guid VersionId, byte[] RowVersion, SaveVersionInput Input) : ICommand<Result<SavedVersion>>;
