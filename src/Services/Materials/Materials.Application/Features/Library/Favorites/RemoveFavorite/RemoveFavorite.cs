using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Library.Favorites.RemoveFavorite;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record RemoveFavorite(Guid ClientEventId, Guid ContentId) : ICommand, IRerunnableCommand;
