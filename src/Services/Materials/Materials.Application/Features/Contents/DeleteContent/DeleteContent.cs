using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Contents.DeleteContent;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record DeleteContent(Guid ContentId) : ICommand, IRerunnableCommand;
