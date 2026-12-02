namespace Materials.Infrastructure.Outbox;

/// <summary>Port wyjścia zdarzeń poza proces (broker). Implementację wybiera host przez <c>Events:Transport</c>.</summary>
public interface IEventTransport
{
    /// <param name="messageId"><see cref="OutboxMessage.Id"/>; po stronie odbiorcy służy do eliminowania duplikatów (dostarczanie jest co najmniej raz).</param>
    /// <param name="message">Rekord z <c>Materials.Contracts</c> odtworzony z <see cref="OutboxMessage"/> przez <see cref="EventTypeRegistry"/>.</param>
    Task PublishAsync(Guid messageId, object message, CancellationToken ct);
}
