using Materials.Shared.Outbox;

namespace Materials.Api.Outbox;

/// <summary>Transport niczego nie wysyłający (<c>Events:Transport = none</c>): testy i praca lokalna.</summary>
public sealed partial class NullEventTransport(ILogger<NullEventTransport> logger) : IEventTransport
{
    public Task PublishAsync(Guid messageId, object message, CancellationToken ct)
    {
        LogSkipped(messageId, message.GetType().Name);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Transport none: pominięto wiadomość {MessageId} ({Type})")]
    private partial void LogSkipped(Guid messageId, string type);
}
