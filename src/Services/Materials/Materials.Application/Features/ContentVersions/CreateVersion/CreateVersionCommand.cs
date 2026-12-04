using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.CreateVersion;

public sealed record CreateVersionCommand(Guid ContentId, string? Language, Guid? FromVersionId) : ICommand<Result<WrittenVersion>>;
