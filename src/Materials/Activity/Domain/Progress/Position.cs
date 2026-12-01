namespace Materials.Activity.Domain.Progress;

/// <summary>Pozycja czytania w tekście wersji (D9: w języku wersji, bo długość tekstu różni się między językami); nieujemna.</summary>
public readonly record struct Position
{
    private Position(int value) => Value = value;

    public int Value { get; }

    public static bool TryCreate(int value, out Position position)
    {
        position = value >= 0 ? new Position(value) : default;
        return value >= 0;
    }
}
