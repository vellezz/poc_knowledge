namespace Materials.Infrastructure.Messaging;

/// <summary>
/// Konsument wiadomości z magistrali, zgłaszany przez kontekst: typ konsumenta i stała nazwa jego kolejki (inne serwisy
/// i operatorzy widzą ją w brokerze, więc nie wynika z nazwy klasy).
/// </summary>
public sealed record MessagingConsumer(Type ConsumerType, string QueueName);
