using Materials.Application.Features.Library.ClientEvents;
using Materials.Domain.Library.Favorites;

namespace Materials.Application.Features.Library.Favorites.RemoveFavorite;

public sealed record RemoveFavoriteCommand(Guid ClientEventId, FavoriteKind Kind, Guid SubjectId) : IClientEventCommand;
