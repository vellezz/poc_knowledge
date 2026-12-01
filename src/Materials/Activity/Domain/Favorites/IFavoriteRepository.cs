using Materials.Activity.Domain.Common;

namespace Materials.Activity.Domain.Favorites;

public interface IFavoriteRepository
{
    Task<bool> ExistsAsync(UserId userId, Guid contentId, CancellationToken ct);

    /// <summary>Dopisuje do zapisu jednostki pracy; równoległe dodanie tego samego materiału — indeks unikalny i ponowienie zdarzenia.</summary>
    void Add(Favorite favorite);

    /// <summary>Twarde usunięcie wiersza użytkownika (od razu); brak wiersza to nie błąd.</summary>
    Task RemoveAsync(UserId userId, Guid contentId, CancellationToken ct);
}
