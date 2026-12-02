using System.ComponentModel.DataAnnotations;

namespace Materials.Infrastructure.Outbox;

/// <summary>Sekcja <c>Outbox</c>.</summary>
public sealed class OutboxOptions
{
    public const string Section = "Outbox";

    /// <summary>Wyłączone: tło nie startuje (testy wołają <c>DispatchOnceAsync</c> same).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Maksymalna liczba wiadomości na źródło i kanał w jednym przebiegu.</summary>
    [Range(1, 1000)]
    public int BatchSize { get; set; } = 100;

    [Range(typeof(TimeSpan), "00:00:00.001", "01:00:00")]
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Limit dostarczenia jednej wiadomości w jednym kanale (transport albo subskrybenci); po przekroczeniu to błąd dostarczenia w tym kanale.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:05:00")]
    public TimeSpan DeliveryTimeout { get; set; } = TimeSpan.FromSeconds(30);
}

/// <summary>Sekcja <c>Events</c>.</summary>
public sealed class EventsOptions
{
    public const string Section = "Events";

    /// <summary>Bez brokera: kanał transportu tylko oznacza wiadomości jako dostarczone, działają subskrybenci w procesie (testy, praca lokalna).</summary>
    public const string NoTransport = "none";

    /// <summary>MassTransit na RabbitMQ (sekcja <c>RabbitMq</c>).</summary>
    public const string RabbitMqTransport = "rabbitmq";

    /// <summary>Transport zdarzeń: <c>none</c> (domyślnie) albo <c>rabbitmq</c>.</summary>
    public string Transport { get; set; } = NoTransport;
}
