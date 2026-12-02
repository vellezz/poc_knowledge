using System.Collections.Frozen;
using Materials.Contracts;

namespace Materials.Infrastructure.Outbox;

/// <summary>Mapuje nazwę z <see cref="OutboxMessage.Type"/> na typ kontraktu z <c>Materials.Contracts</c>.</summary>
public static class EventTypeRegistry
{
    private static readonly FrozenDictionary<string, Type> Types = typeof(ContentPublished).Assembly
        .GetExportedTypes()
        .Where(t => t is { IsClass: true, IsAbstract: false } && t.Namespace == "Materials.Contracts")
        .ToFrozenDictionary(t => t.Name);

    public static Type Resolve(string type)
        => Types.TryGetValue(type, out var resolved)
            ? resolved
            : throw new InvalidOperationException(
                $"Nieznany typ zdarzenia '{type}'. Znane typy: {string.Join(", ", Types.Keys.Order())}.");
}
