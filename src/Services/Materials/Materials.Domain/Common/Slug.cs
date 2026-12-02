using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Domain.Common;

/// <summary>Slug materiału albo kursu: kod własny (<see cref="CodeFormat"/>) do <see cref="MaxLength"/> znaków, unikalny w swoim rodzaju.</summary>
public readonly record struct Slug
{
    public const int MaxLength = 200;

    private Slug(string value) => Value = value;

    public string Value { get; }

    /// <summary>Slug z wejścia; zły format to błąd walidacji pola <paramref name="field"/>.</summary>
    public static Result<Slug> Create(string? value, string field = "slug")
        => CodeFormat.IsWellFormed(value, MaxLength)
            ? new Slug(value!)
            : Failure.Validation(CodeFormat.Violation(field, MaxLength));

    /// <summary>Wartość już zapisana (odczyt z bazy).</summary>
    public static Slug FromTrusted(string value) => new(value);

    public override string ToString() => Value;
}
