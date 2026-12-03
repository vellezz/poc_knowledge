using Materials.Application.Features.Library.ClientEvents;

namespace Materials.Application.Features.Library.Favorites.RemoveFavorite;

public sealed record RemoveFavoriteCommand(Guid ClientEventId, Guid ContentId) : IClientEventCommand;
