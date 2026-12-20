using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Contents.DuplicateContent;

/// <summary>A new material that starts as a draft copied from the given version.</summary>
public sealed record DuplicateContentCommand(Guid VersionId) : ICommand<Result<DuplicatedContent>>;
