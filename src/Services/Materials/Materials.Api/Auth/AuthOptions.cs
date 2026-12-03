using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Auth;

public sealed class AuthOptions
{
    public const string Section = "Auth";

    [Required]
    public string Authority { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    public string[] Audiences { get; set; } = [];

    // A symmetric test key instead of the issuer's OIDC metadata; refused outside Development and Testing.
    public string? SigningKey { get; set; }
}
