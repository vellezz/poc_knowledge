using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Library.Favorites.RemoveFavorite;

/// <summary>
/// Zdarzenie klienta <c>favorite_removed</c>: usunięcie własnego wpisu ulubionych. Nie wymaga dostępności materiału
/// w Katalogu — użytkownik musi móc usunąć wpis także po usunięciu materiału albo zmianie jego experience.
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record RemoveFavorite(Guid ClientEventId, Guid ContentId) : ICommand, IRerunnableCommand;
