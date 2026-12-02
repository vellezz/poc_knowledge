namespace Materials.Infrastructure.Messaging;

/// <summary>
/// Stałe nazewnictwo topologii RabbitMQ, na którym polegają inne serwisy (wiążą swoje kolejki z tymi exchange'ami).
/// Opis dla odbiorców: <c>docs/contracts/events.md</c>.
/// </summary>
public static class MessagingTopology
{
    /// <summary>
    /// Prefiks exchange'a typu wiadomości: rekord <c>Materials.Contracts.X</c> wychodzi na exchange (fanout, trwały)
    /// <c>Materials.Contracts:X</c> — tak samo, jak nazwałby go domyślnie MassTransit odbiorcy, ale niezależnie od
    /// przestrzeni nazw CLR (przeniesienie typu nie zmieni nazwy).
    /// </summary>
    public const string ContractExchangePrefix = "Materials.Contracts:";

    /// <summary>Przyrostek kolejki wiadomości, których konsument nie obsłużył (po ponowieniach).</summary>
    public const string ErrorQueueSuffix = "_error";

    /// <summary>Nazwa exchange'a, na który wychodzi kontrakt danego typu.</summary>
    public static string ExchangeFor(Type contract) => ContractExchangePrefix + contract.Name;
}
