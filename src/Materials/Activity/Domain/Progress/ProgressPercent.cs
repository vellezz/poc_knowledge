namespace Materials.Activity.Domain.Progress;

/// <summary>Procent postępu czytania zgłoszony przez klienta: 0–100.</summary>
public readonly record struct ProgressPercent
{
    public const int Max = 100;

    private ProgressPercent(int value) => Value = value;

    public int Value { get; }

    public static bool TryCreate(int value, out ProgressPercent percent)
    {
        percent = value is >= 0 and <= Max ? new ProgressPercent(value) : default;
        return value is >= 0 and <= Max;
    }
}
