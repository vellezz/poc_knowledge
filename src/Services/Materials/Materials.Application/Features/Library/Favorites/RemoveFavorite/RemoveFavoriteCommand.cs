using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Library.Favorites.RemoveFavorite;

public sealed record RemoveFavoriteCommand(Guid ClientEventId, Guid ContentId) : ICommand;
