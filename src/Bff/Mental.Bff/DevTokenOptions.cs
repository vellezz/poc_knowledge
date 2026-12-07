namespace Mental.Bff;

// What GET /dev/token offers: the user types with their scopes and the audiences of the services behind this BFF.
public sealed class DevTokenOptions
{
    // The services behind this BFF; the token carries them besides this BFF's own audience (Auth:Audiences).
    public string[] Audiences { get; set; } = [];

    // The user type used when the request names none; one of UserTypes.
    public string DefaultUserType { get; set; } = string.Empty;

    // User type → its scope (space separated).
    public Dictionary<string, string> UserTypes { get; set; } = new(StringComparer.Ordinal);

    // Every scope some user type has: the choice of the scope parameter.
    public IReadOnlyList<string> Scopes
        => [.. UserTypes.Values.SelectMany(scope => scope.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
