namespace Materials.Catalog.Domain.Common;

/// <summary>Slug materiału albo kursu: kod własny (<see cref="CodeFormat"/>) do <see cref="MaxLength"/> znaków, unikalny w swoim rodzaju.</summary>
public readonly record struct Slug
{
    public const int MaxLength = 200;

    private Slug(string value) => Value = value;

    public string Value { get; }

    public static bool TryCreate(string? value, out Slug slug)
    {
        slug = CodeFormat.IsWellFormed(value, MaxLength) ? new Slug(value!) : default;
        return slug.Value is not null;
    }

    /// <summary>Wartość już zapisana (odczyt z bazy).</summary>
    public static Slug FromTrusted(string value) => new(value);

    public override string ToString() => Value;
}
