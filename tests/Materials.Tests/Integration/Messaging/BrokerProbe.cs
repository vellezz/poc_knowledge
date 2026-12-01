using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace Materials.Tests.Integration.Messaging;

/// <summary>Wiadomość odebrana z brokera tak, jak widzi ją inny serwis: koperta MassTransit (JSON) i właściwości AMQP.</summary>
internal sealed record ReceivedMessage(string? AmqpMessageId, JsonElement Envelope)
{
    public Guid MessageId => Envelope.GetProperty("messageId").GetGuid();

    public IReadOnlyList<string> MessageType => [.. Envelope.GetProperty("messageType").EnumerateArray().Select(t => t.GetString()!)];

    public JsonElement Message => Envelope.GetProperty("message");
}

/// <summary>
/// Odbiorca „z zewnątrz” bez MassTransit: własna kolejka (wyłączna, tymczasowa) związana z exchange'em kontraktu po
/// jego nazwie — tak, jak wiąże się inny serwis. Odebrane wiadomości trafiają do kanału, test na nie czeka.
/// </summary>
internal sealed class BrokerProbe : IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly Channel<ReceivedMessage> _received = Channel.CreateUnbounded<ReceivedMessage>();

    private BrokerProbe(IConnection connection, IChannel channel)
    {
        _connection = connection;
        _channel = channel;
    }

    /// <summary>Kolejka związana z exchange'em <paramref name="exchange"/> (deklarowanym jak w MassTransit: fanout, trwały).</summary>
    public static async Task<BrokerProbe> BindAsync(ConnectionFactory factory, string exchange)
    {
        var ct = TestContext.Current.CancellationToken;
        var connection = await factory.CreateConnectionAsync(ct);
        var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        var probe = new BrokerProbe(connection, channel);

        await channel.ExchangeDeclareAsync(exchange, ExchangeType.Fanout, durable: true, autoDelete: false, cancellationToken: ct);
        var queue = await channel.QueueDeclareAsync(string.Empty, durable: false, exclusive: true, autoDelete: true, cancellationToken: ct);
        await channel.QueueBindAsync(queue.QueueName, exchange, string.Empty, cancellationToken: ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) =>
        {
            var envelope = JsonDocument.Parse(Encoding.UTF8.GetString(delivery.Body.Span)).RootElement.Clone();
            probe._received.Writer.TryWrite(new ReceivedMessage(delivery.BasicProperties.MessageId, envelope));
            return Task.CompletedTask;
        };
        await channel.BasicConsumeAsync(queue.QueueName, autoAck: true, consumer, ct);
        return probe;
    }

    /// <summary>Następna odebrana wiadomość albo <see cref="TimeoutException"/>.</summary>
    public async Task<ReceivedMessage> NextAsync(TimeSpan timeout)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cts.CancelAfter(timeout);
        try
        {
            return await _received.Reader.ReadAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!TestContext.Current.CancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Brak wiadomości w ciągu {timeout}.");
        }
    }

    /// <summary>Liczba gotowych wiadomości w kolejce (0, gdy kolejka jeszcze nie istnieje).</summary>
    public static async Task<uint> QueueDepthAsync(ConnectionFactory factory, string queue)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        try
        {
            return (await channel.QueueDeclarePassiveAsync(queue, ct)).MessageCount;
        }
        catch (OperationInterruptedException e) when (e.ShutdownReason?.ReplyCode == 404)
        {
            return 0;
        }
    }

    /// <summary>Publikuje surowe bajty na exchange (np. wiadomość, której nie da się odczytać).</summary>
    public static async Task PublishRawAsync(ConnectionFactory factory, string exchange, byte[] body, string contentType)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        var properties = new BasicProperties { ContentType = contentType, MessageId = Guid.NewGuid().ToString(), Persistent = true };
        await channel.BasicPublishAsync(exchange, string.Empty, mandatory: false, properties, body, ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _channel.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
