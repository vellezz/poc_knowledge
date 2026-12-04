using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Application.Features.Library;

public static class LibraryUser
{
    public static Result<UserId> RequireUserId(this ICurrentUser user)
        => UserId.Create(user.Subject).TryGetValue(out var userId, out _) ? userId : AuthorizationFailures.UserRequired;
}
