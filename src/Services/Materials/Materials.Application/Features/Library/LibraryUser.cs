using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Library.Common;

namespace Materials.Application.Features.Library;

/// <summary>Właściciel biblioteki w komendach „moje”: wyłącznie <c>sub</c> użytkownika żądania, nigdy wartość z treści.</summary>
public static class LibraryUser
{
    /// <summary>
    /// Identyfikator użytkownika z <c>sub</c>. API odpowiada 401, zanim token bez <c>sub</c> (albo z dłuższym niż
    /// <see cref="UserId.MaxLength"/> znaków) dotrze do komendy, więc brak użytkownika to błąd programu.
    /// </summary>
    public static UserId LibraryUserId(this ICurrentUser user)
        => UserId.From(user.Subject ?? throw new InvalidOperationException("Komenda biblioteki wymaga użytkownika z claimem sub."));
}
