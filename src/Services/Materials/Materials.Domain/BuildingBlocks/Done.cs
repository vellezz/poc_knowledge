namespace Materials.Domain.BuildingBlocks;

/// <summary>Wartość sukcesu żądania, które nic nie zwraca, a nie jest komendą (sprawdzenie kodów żądania); komendy zwracają <see cref="Result"/>.</summary>
public sealed record Done
{
    public static readonly Done Value = new();

    private Done()
    {
    }
}
