using System.Collections.Concurrent;
using Materials.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Materials.IntegrationTests.Outbox;

/// <summary>Transport zapisujący to, co przyjął; zachowanie (błąd, bramka) ustawia test.</summary>
internal sealed class RecordingTransport : IEventTransport
{
    private readonly ConcurrentQueue<Guid> _published = new();

    /// <summary>Wywoływane przed zapisem; rzucenie wyjątku oznacza odrzucenie wiadomości przez transport.</summary>
    public Func<Guid, object, CancellationToken, Task>? OnPublish { get; set; }

    /// <summary>Wywoływane po zapisie przyjętej wiadomości (sygnał dla testu zamiast odpytywania).</summary>
    public Action<Guid>? OnPublished { get; set; }

    public Guid[] Published => [.. _published];

    public async Task PublishAsync(Guid messageId, object message, CancellationToken ct)
    {
        if (OnPublish is not null)
            await OnPublish(messageId, message, ct);
        _published.Enqueue(messageId);
        OnPublished?.Invoke(messageId);
    }
}

/// <summary>Subskrybent obsługujący zadany typ, który potrafi zawodzić.</summary>
internal sealed class RecordingSubscriber(Type? handled = null) : IEventSubscriber
{
    private readonly ConcurrentQueue<object> _handled = new();

    public bool Fail { get; set; }

    /// <summary>Zawodzi tylko dla wiadomości spełniających warunek (obok <see cref="Fail"/>).</summary>
    public Func<object, bool>? FailWhen { get; set; }

    public object[] Handled => [.. _handled];

    public bool Handles(Type messageType) => handled is null || handled == messageType;

    public Task HandleAsync(object message, CancellationToken ct)
    {
        if (Fail || FailWhen?.Invoke(message) == true)
            throw new InvalidOperationException("subscriber failed");
        _handled.Enqueue(message);
        return Task.CompletedTask;
    }
}

/// <summary>Zbiera wpisy logu (poziom, sformatowany tekst) z całego hosta.</summary>
internal sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<(LogLevel Level, string Category, string Message)> _entries = new();

    public (LogLevel Level, string Category, string Message)[] Entries => [.. _entries];

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _entries);

    public void Dispose()
    {
    }

    private sealed class Logger(string category, ConcurrentQueue<(LogLevel, string, string)> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => entries.Enqueue((logLevel, category, formatter(state, exception)));
    }
}

/// <summary>Kontekst na potrzeby testów: drugi outbox w osobnym schemacie, jak późniejszy outbox modułu Aktywności.</summary>
internal sealed class SecondOutboxContext(DbContextOptions<SecondOutboxContext> options) : DbContext(options)
{
    public const string Schema = "testoutbox";
    public const string Table = "second_message";

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        => builder.Properties<DateTimeOffset>()
            .HaveConversion<Materials.Infrastructure.Persistence.UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<OutboxMessage>(e =>
        {
            e.ToTable(Table, Schema);
            e.HasKey(m => m.Id);
            e.Property(m => m.Id).HasColumnName("tsm_id");
            e.Property(m => m.Type).HasColumnName("tsm_type").HasMaxLength(200);
            e.Property(m => m.Payload).HasColumnName("tsm_payload");
            e.Property(m => m.CreatedAt).HasColumnName("tsm_created_at");
            e.Property(m => m.PublishedAt).HasColumnName("tsm_published_at");
            e.Property(m => m.HandledAt).HasColumnName("tsm_handled_at");
            e.Property(m => m.SentAt).HasColumnName("tsm_sent_at");
        });
}

/// <summary>Ustawienia <see cref="DbSubscriber"/> (singleton, żeby test mógł je zmieniać).</summary>
internal sealed class DbSubscriberSettings
{
    private int _calls;

    public string Code { get; set; } = "x";

    public Func<int, bool>? FailOn { get; set; }

    public int NextCall() => Interlocked.Increment(ref _calls);
}

/// <summary>Subskrybent zależny od zakresowego DbContextu: dodaje encję i zapisuje albo zawodzi bez zapisu.</summary>
internal sealed class DbSubscriber(Materials.Infrastructure.Persistence.Catalog.CatalogDbContext db, DbSubscriberSettings settings) : IEventSubscriber
{
    public bool Handles(Type messageType) => true;

    public async Task HandleAsync(object message, CancellationToken ct)
    {
        var call = settings.NextCall();
        db.Set<Materials.Infrastructure.Persistence.Catalog.ReadModel.Experience>().Add(new() { Id = Guid.NewGuid(), Code = $"{settings.Code}-{call}", Name = "test" });
        if (settings.FailOn?.Invoke(call) == true)
            throw new InvalidOperationException("subscriber failed after changing an entity");
        await db.SaveChangesAsync(ct);
    }
}
