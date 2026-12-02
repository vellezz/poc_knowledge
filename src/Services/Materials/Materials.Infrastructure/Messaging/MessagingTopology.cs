namespace Materials.Infrastructure.Messaging;

public static class MessagingTopology
{
    public const string ContractExchangePrefix = "Materials.Contracts:";

    public const string ErrorQueueSuffix = "_error";

    public static string ExchangeFor(Type contract) => ContractExchangePrefix + contract.Name;
}
