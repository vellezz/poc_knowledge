using MassTransit;
using Materials.Infrastructure.Outbox;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Messaging;

/// <summary>
/// <see cref="IEventTransport"/> na MassTransit/RabbitMQ (<c>Events:Transport = rabbitmq</c>). Publikuje rekord kontraktu
/// na exchange jego typu z <c>MessageId</c> = identyfikator wiersza outboxa i kończy się dopiero po potwierdzeniu
/// brokera (publisher confirms) — dispatcher oznacza wiersz jako dostarczony do brokera i bierze następny dopiero potem,
/// więc kolejność w źródle zostaje zachowana. Brak potwierdzenia w <see cref="RabbitMqOptions.PublishTimeout"/> (np. broker
/// niedostępny) to <see cref="TimeoutException"/>: wiadomość czeka w kanale transportu outboxa i jest ponawiana (kanał
/// subskrybentów w procesie działa dalej niezależnie).
/// </summary>
public sealed class MassTransitEventTransport(IBus bus, IOptions<RabbitMqOptions> options) : IEventTransport
{
    public async Task PublishAsync(Guid messageId, object message, CancellationToken ct)
    {
        var limit = options.Value.PublishTimeout;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(limit);
        try
        {
            // WaitAsync: publikacja czekająca na połączenie też kończy się w limicie.
            await bus.Publish(message, message.GetType(), Pipe.Execute<PublishContext>(context => context.MessageId = messageId), timeout.Token)
                .WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Broker nie potwierdził publikacji {message.GetType().Name} ({messageId}) w ciągu {limit}.");
        }
    }
}
