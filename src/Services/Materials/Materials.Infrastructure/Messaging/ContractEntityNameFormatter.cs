using MassTransit;
using Materials.Contracts;

namespace Materials.Infrastructure.Messaging;

/// <summary>
/// Nazwy exchange'y: kontrakty z <c>Materials.Contracts</c> wg <see cref="MessagingTopology.ExchangeFor"/>, pozostałe
/// typy (np. komunikaty błędów MassTransit) wg formatera domyślnego.
/// </summary>
public sealed class ContractEntityNameFormatter(IEntityNameFormatter fallback) : IEntityNameFormatter
{
    private static readonly System.Reflection.Assembly Contracts = typeof(ContentPublished).Assembly;

    public string FormatEntityName<T>()
        => typeof(T).Assembly == Contracts && !typeof(T).IsGenericType
            ? MessagingTopology.ExchangeFor(typeof(T))
            : fallback.FormatEntityName<T>();
}
