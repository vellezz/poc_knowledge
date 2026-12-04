using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Contents.CreateContent;

public sealed record CreateContentCommand(string? Slug, string? Type) : ICommand<Result<Guid>>;
