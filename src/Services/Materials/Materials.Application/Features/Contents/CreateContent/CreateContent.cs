using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Contents.CreateContent;

/// <summary>Nowy materiał (<c>POST /v1/editorial/contents</c>). Wynik to identyfikator materiału.</summary>
[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record CreateContent(string? Slug, string? Type) : ICommand<Result<Guid>>, IRerunnableCommand;
