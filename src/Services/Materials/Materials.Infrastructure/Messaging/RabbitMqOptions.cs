using System.ComponentModel.DataAnnotations;

namespace Materials.Infrastructure.Messaging;

/// <summary>
/// Sekcja <c>RabbitMq</c>: połączenie z brokerem, limit publikacji i ponowienia konsumentów. Używana tylko przy
/// <c>Events:Transport = rabbitmq</c>; wtedy <see cref="Host"/> jest wymagany. Hasło podaje środowisko (zmienna
/// <c>RabbitMq__Password</c>, sekret), nigdy plik w repozytorium.
/// </summary>
public sealed class RabbitMqOptions
{
    public const string Section = "RabbitMq";

    /// <summary>Nazwa hosta brokera (bez domyślnej wartości: transport <c>rabbitmq</c> bez niej nie wystartuje).</summary>
    public string? Host { get; set; }

    [Range(1, 65535)]
    public int Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string? Username { get; set; }

    public string? Password { get; set; }

    public bool UseSsl { get; set; }

    /// <summary>
    /// Najdłuższe oczekiwanie na potwierdzenie publikacji przez brokera; po nim publikacja rzuca
    /// <see cref="TimeoutException"/>, a wiadomość zostaje w outboxie. Krótszy niż <c>Outbox:DeliveryTimeout</c>.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:05:00")]
    public TimeSpan PublishTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Ile razy konsument ponawia wiadomość po błędzie technicznym, zanim trafi ona do kolejki <c>_error</c>.</summary>
    [Range(0, 20)]
    public int RetryLimit { get; set; } = 3;

    /// <summary>Odstęp przed pierwszym ponowieniem.</summary>
    [Range(typeof(TimeSpan), "00:00:00", "00:10:00")]
    public TimeSpan RetryInitialInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>O ile rośnie odstęp przy każdym kolejnym ponowieniu (1 s, 3 s, 5 s przy wartościach domyślnych).</summary>
    [Range(typeof(TimeSpan), "00:00:00", "00:10:00")]
    public TimeSpan RetryIntervalIncrement { get; set; } = TimeSpan.FromSeconds(2);
}
