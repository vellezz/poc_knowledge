namespace Materials.Activity.Domain.Common;

/// <summary>
/// Identyfikator użytkownika: <c>sub</c> tokenu czytelnika albo pole wiadomości innego serwisu. Kolumny <c>*_user_id</c>
/// mieszczą najwyżej <see cref="MaxLength"/> znaków.
/// </summary>
public readonly record struct UserId(string Value)
{
    public const int MaxLength = 64;

    /// <summary>Czy tekst może być identyfikatorem użytkownika (niepusty, najwyżej <see cref="MaxLength"/> znaków).</summary>
    public static bool IsWellFormed(string? value) => value is { Length: > 0 and <= MaxLength };

    public static UserId From(string value) => new(value ?? throw new ArgumentNullException(nameof(value)));

    public override string ToString() => Value;
}
