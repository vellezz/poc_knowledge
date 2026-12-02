using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Contents.DeleteContent;

/// <summary>Miękkie usunięcie materiału (<c>DELETE /v1/editorial/contents/{id}</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record DeleteContent(Guid ContentId) : ICommand, IRerunnableCommand;
