using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Library.Favorites.RemoveFavorite;

public sealed record RemoveFavorite(Guid ClientEventId, Guid ContentId) : ICommand;
