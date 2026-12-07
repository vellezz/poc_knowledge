namespace Mental.Bff;

// What a test token from GET /dev/token carries besides this BFF's own audience (Auth:Audiences).
public sealed class DevTokenOptions
{
    // The services behind this BFF; the BFF passes the token on to them unchanged.
    public string[] Audiences { get; set; } = [];

    // Default scope (space separated) when the request names none.
    public string Scopes { get; set; } = string.Empty;
}
