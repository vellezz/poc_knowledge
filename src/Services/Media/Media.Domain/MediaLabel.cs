using Media.Domain.BuildingBlocks;

namespace Media.Domain;

/// <summary>A word editors sort files with; written in small letters, so "Sen" and "sen" are one label.</summary>
public readonly record struct MediaLabel
{
    public const int MaxLength = 40;

    private MediaLabel(string value) => Value = value;

    public string Value { get; }

    public static Result<MediaLabel> Create(string? value)
    {
        var name = string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
        if (name.Length is 0 or > MaxLength || name.Contains(','))
            return Failure.Validation(ValidationError.ForField("labels", MediaErrorCodes.InvalidValue, $"Etykieta ma od 1 do {MaxLength} znaków i nie zawiera przecinka."));
        return new MediaLabel(name);
    }

    public static MediaLabel FromStored(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new MediaLabel(value);
    }

    public override string ToString() => Value;
}
