using System.ComponentModel.DataAnnotations;

namespace Mental.Bff;

public sealed class AuthOptions
{
    [Required]
    public string Authority { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    public string[] Audiences { get; set; } = [];

    // A symmetric test key instead of the issuer's OIDC metadata; refused outside Development and Testing.
    public string? SigningKey { get; set; }
}
