using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Contents.CreateContent;

public sealed record CreateContent(string? Slug, string? Type) : ICommand<Result<Guid>>;
