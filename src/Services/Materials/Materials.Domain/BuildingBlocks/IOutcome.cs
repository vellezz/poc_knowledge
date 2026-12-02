namespace Materials.Domain.BuildingBlocks;

/// <summary>
/// Wynik, który może być porażką — to, co o wyniku musi wiedzieć kod niezależny od typu wartości (np. potok komend):
/// czy się nie udało i jak zbudować porażkę tego samego typu.
/// </summary>
public interface IOutcome<out TSelf>
    where TSelf : IOutcome<TSelf>
{
    Failure? Failure { get; }

    static abstract TSelf Fail(Failure failure);
}
