using System.Collections.Concurrent;
using System.Reflection;
using Materials.Application.BuildingBlocks;
using Materials.Domain.BuildingBlocks;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure.Events;

/// <summary>
/// <see cref="IDomainEventDispatcher"/> wzorca: handlery zdarzenia bierze z zakresu dopiero przy dostarczeniu (handler może
/// zależeć od kontekstu zapisu, który właśnie zapisuje), w kolejności rejestracji.
/// </summary>
internal sealed class DomainEventDispatcher(IServiceProvider services) : IDomainEventDispatcher
{
    private static readonly MethodInfo HandleMethod =
        typeof(DomainEventDispatcher).GetMethod(nameof(HandleAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly ConcurrentDictionary<Type, Func<IServiceProvider, IDomainEvent, CancellationToken, Task>> Handlers = new();

    public Task DispatchAsync(IDomainEvent domainEvent, CancellationToken ct)
        => Handlers.GetOrAdd(domainEvent.GetType(), static type =>
                HandleMethod.MakeGenericMethod(type).CreateDelegate<Func<IServiceProvider, IDomainEvent, CancellationToken, Task>>())
            (services, domainEvent, ct);

    private static async Task HandleAsync<TEvent>(IServiceProvider services, IDomainEvent domainEvent, CancellationToken ct)
        where TEvent : IDomainEvent
    {
        foreach (var handler in services.GetServices<IDomainEventHandler<TEvent>>())
        {
            await handler.HandleAsync((TEvent)domainEvent, ct);
        }
    }
}
