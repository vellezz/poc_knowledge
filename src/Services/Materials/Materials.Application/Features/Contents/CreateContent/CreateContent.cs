using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Contents.CreateContent;

[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record CreateContent(string? Slug, string? Type) : ICommand<Result<Guid>>, IRerunnableCommand;
