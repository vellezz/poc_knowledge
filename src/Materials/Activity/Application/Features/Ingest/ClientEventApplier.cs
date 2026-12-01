using DomainClientEvent = Materials.Activity.Domain.ClientEvents.ClientEvent;

namespace Materials.Activity.Application.Features.Ingest;

/// <summary>Obsługa zdarzeń jednego podtypu <typeparamref name="TEvent"/> (typ z <see cref="IClientEventApplier.Type"/>).</summary>
internal abstract class ClientEventApplier<TEvent> : IClientEventApplier
    where TEvent : DomainClientEvent
{
    public abstract string Type { get; }

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct) => PrepareAsync(incoming, (TEvent)incoming.Event, ct);

    public Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
        => ApplyAsync(incoming, (TEvent)incoming.Event, preparation, ct);

    protected abstract Task<Preparation> PrepareAsync(IncomingEvent incoming, TEvent e, CancellationToken ct);

    protected abstract Task ApplyAsync(IncomingEvent incoming, TEvent e, Preparation preparation, CancellationToken ct);
}
