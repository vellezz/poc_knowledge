using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Application.Features.Library;

public static class LibraryUser
{
    public static Result<UserId> RequireUserId(this ICurrentUser user)
        => user.Subject is { } subject && UserId.IsWellFormed(subject) ? UserId.From(subject) : AuthorizationFailures.UserRequired;
}
