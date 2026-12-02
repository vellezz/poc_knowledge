using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Favorites;

public interface IFavoriteRepository
{
    /// <summary>Wpis ulubionych użytkownika dla materiału albo <c>null</c>.</summary>
    Task<Favorite?> FindAsync(UserId userId, Guid contentId, CancellationToken ct);

    /// <summary>Nowy wpis; równoległe dodanie tego samego materiału rozstrzyga indeks unikalny (ponowienie widzi wpis).</summary>
    void Add(Favorite favorite);

    /// <summary>Twarde usunięcie wpisu (dane osobowe).</summary>
    void Remove(Favorite favorite);
}
