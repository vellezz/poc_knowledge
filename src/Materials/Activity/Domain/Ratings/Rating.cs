namespace Materials.Activity.Domain.Ratings;

/// <summary>Ocena materiału: liczba całkowita <see cref="Min"/>–<see cref="Max"/>.</summary>
public readonly record struct Rating
{
    public const int Min = 1;
    public const int Max = 5;

    private Rating(int value) => Value = value;

    public int Value { get; }

    public static bool TryCreate(int value, out Rating rating)
    {
        rating = value is >= Min and <= Max ? new Rating(value) : default;
        return value is >= Min and <= Max;
    }

    /// <summary>Ocena zapisana w bazie (ograniczenie <c>CHECK</c> pilnuje zakresu).</summary>
    public static Rating FromTrusted(int value) => new(value);
}
