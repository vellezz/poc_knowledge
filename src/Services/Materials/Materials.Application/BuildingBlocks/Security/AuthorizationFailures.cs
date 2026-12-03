using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks.Security;

public static class AuthorizationFailures
{
    public static readonly Failure UserRequired =
        Failure.Unauthorized("Dane użytkownika wymagają tokenu z identyfikatorem użytkownika (sub, do 64 znaków).");

    public static readonly Failure EditorRequired =
        Failure.Unauthorized("Operacje redakcyjne wymagają tokenu z identyfikatorem użytkownika (sub).");
}
