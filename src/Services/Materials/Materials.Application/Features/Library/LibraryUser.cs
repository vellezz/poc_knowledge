using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Application.Features.Library;

/// <summary>Właściciel biblioteki w komendach i zapytaniach „moje”: wyłącznie <c>sub</c> użytkownika żądania, nigdy wartość z treści.</summary>
public static class LibraryUser
{
    /// <summary>
    /// Identyfikator użytkownika z <c>sub</c> albo 401 <see cref="AuthorizationFailures.UserRequired"/>, gdy tokenu nie ma,
    /// nie niesie <c>sub</c> albo <c>sub</c> ma więcej niż <see cref="UserId.MaxLength"/> znaków.
    /// </summary>
    public static Result<UserId> RequireUserId(this ICurrentUser user)
        => user.Subject is { } subject && UserId.IsWellFormed(subject) ? UserId.From(subject) : AuthorizationFailures.UserRequired;
}
