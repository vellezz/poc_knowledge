using MassTransit;
using Materials.Contracts;

namespace Materials.Infrastructure.Messaging;

public sealed class ContractEntityNameFormatter(IEntityNameFormatter fallback) : IEntityNameFormatter
{
    private static readonly System.Reflection.Assembly Contracts = typeof(ContentPublished).Assembly;

    public string FormatEntityName<T>()
        => typeof(T).Assembly == Contracts && !typeof(T).IsGenericType
            ? MessagingTopology.ExchangeFor(typeof(T))
            : fallback.FormatEntityName<T>();
}
