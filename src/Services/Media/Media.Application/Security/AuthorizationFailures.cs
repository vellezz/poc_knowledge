using Media.Domain.BuildingBlocks;

namespace Media.Application.Security;

public static class AuthorizationFailures
{
    public static readonly Failure EditorRequired =
        Failure.Unauthorized("Wgranie pliku wymaga tokenu z identyfikatorem użytkownika (sub).");
}
