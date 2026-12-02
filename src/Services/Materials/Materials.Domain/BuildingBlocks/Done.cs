namespace Materials.Domain.BuildingBlocks;

/// <summary>Wartość sukcesu przypadku użycia, który nic nie zwraca (dawne przypadki użycia biblioteki; nowe zwracają <see cref="Result"/>).</summary>
public sealed record Done
{
    public static readonly Done Value = new();

    private Done()
    {
    }
}
