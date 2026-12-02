using System.Data;
using MassTransit;
using Materials.Application.BuildingBlocks;
using Materials.Application.Search;
using Materials.Infrastructure.Persistence.Write;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Infrastructure.Messaging;

/// <summary>
/// Komunikaty serwisu jak we wzorcu organizacji: MassTransit na RabbitMQ z outboxem i inboxem EF na
/// <see cref="MaterialsWriteDbContext"/>. Opis dla odbiorców: <c>docs/contracts/events.md</c>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><b>Outbox transakcyjny:</b> zdarzenia publikowane w trakcie komendy trafiają do <c>OutboxMessage</c> w tej samej
/// transakcji co zmiana danych; na brokera wysyła je proces z <see cref="OutboxDelivery.Enabled"/> (Worker).</item>
/// <item><b>Inbox na każdym konsumencie:</b> odebrana wiadomość jest zapisywana (<c>InboxState</c>, klucz
/// <c>MessageId</c> + konsument), więc ponowne dostarczenie tej samej wiadomości przetwarza się raz; komenda konsumenta i jej
/// wychodzące zdarzenia dzielą jedną transakcję.</item>
/// <item><b>Ponowienia:</b> po 100 ms, 500 ms, 1 s i 5 s, potem kolejka <c>{kolejka}_error</c>; kolejka indeksowania
/// wyszukiwania (<see cref="SearchIndexQueue"/>) ponawia dłużej — patrz <see cref="SearchIndexQueue"/>.</item>
/// <item><b>Kolejki kworum</b> i nazwy kebab-case z prefiksem <see cref="QueuePrefix"/> (np. <c>materials-quiz-completed</c>).</item>
/// <item>Exchange typu kontraktu: <see cref="MessagingTopology.ExchangeFor"/> (stała nazwa, na której polegają inne serwisy).</item>
/// <item>Transakcje outboxa i inboxa w READ COMMITTED (decyzja organizacji; domyślne MassTransit to REPEATABLE READ).</item>
/// </list>
/// Połączenie: <c>ConnectionStrings:RabbitMq</c> (<c>amqp://użytkownik:hasło@host/vhost</c>, sekret ze środowiska). Start hosta
/// nie czeka na brokera: niedostępny broker nie blokuje żądań HTTP ani zapisów, a wiadomości czekają w outboxie.
/// </remarks>
public static class MessagingModule
{
    /// <summary>Prefiks kolejek konsumentów serwisu (nazwa schematu).</summary>
    public const string QueuePrefix = MaterialsWriteDbContext.Schema;

    /// <summary>Nazwa sprawdzenia zdrowia połączenia magistrali (gotowość Workera, w Api tylko raport <c>/health</c>).</summary>
    public const string HealthCheckName = "rabbitmq";

    /// <summary>
    /// Kolejka indeksowania wyszukiwania (konsumenci <c>ContentPublished</c> i <c>ContentWithdrawn</c> w Workerze). Indeks
    /// uzgadnia obecny stan materiału, więc dwa uzgodnienia nie mogą biec naraz (starszy odczyt nadpisałby nowszy): jeden
    /// aktywny konsument w całym klastrze (RabbitMQ single active consumer) i jedna wiadomość naraz.
    /// </summary>
    public const string SearchIndexQueue = QueuePrefix + "-search-index";


    /// <param name="services">Kontener hosta.</param>
    /// <param name="configuration">Konfiguracja z łańcuchem połączenia <c>RabbitMq</c>.</param>
    /// <param name="outboxDelivery">Czy ten proces wysyła wiadomości outboxa na brokera (Worker) czy tylko je zapisuje (Api).</param>
    /// <param name="configureConsumers">Rejestracja konsumentów (Worker); <c>null</c> w Api, które tylko publikuje.</param>
    public static IServiceCollection AddMessaging(
        this IServiceCollection services, IConfiguration configuration, OutboxDelivery outboxDelivery,
        Action<IBusRegistrationConfigurator>? configureConsumers)
    {
        services.AddScoped<IIntegrationEventPublisher, IntegrationEventPublisher>();
        if (BuildTimeDocumentGeneration.IsActive) return services;

        services.AddMassTransit(bus =>
        {
            bus.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter(QueuePrefix, includeNamespace: false));
            configureConsumers?.Invoke(bus);

            bus.AddEntityFrameworkOutbox<MaterialsWriteDbContext>(outbox =>
            {
                outbox.UseSqlServer();
                outbox.IsolationLevel = IsolationLevel.ReadCommitted;
                outbox.UseBusOutbox(busOutbox =>
                {
                    if (outboxDelivery == OutboxDelivery.Disabled) busOutbox.DisableDeliveryService();
                });
            });

            bus.AddConfigureEndpointsCallback((context, queue, endpoint) =>
            {
                var searchIndex = queue == SearchIndexQueue;
                if (searchIndex) ConfigureSearchIndexRecovery(endpoint);
                else endpoint.UseMessageRetry(retry => retry.Intervals(100, 500, 1000, 5000)); // the template's retries
                endpoint.UseEntityFrameworkOutbox<MaterialsWriteDbContext>(context);
                if (searchIndex) endpoint.ConcurrentMessageLimit = 1;
                if (endpoint is not IRabbitMqReceiveEndpointConfigurator rabbitMq) return;
                rabbitMq.SetQuorumQueue();
                if (searchIndex) rabbitMq.SingleActiveConsumer = true;
            });

            bus.ConfigureHealthCheckOptions(health =>
            {
                health.Name = HealthCheckName;
                health.MinimalFailureStatus = HealthStatus.Unhealthy;
                // The Api works without the broker (writes go to the outbox); the Worker, which delivers and consumes, does not.
                health.Tags.Clear();
                if (outboxDelivery == OutboxDelivery.Enabled) health.Tags.Add(HealthTags.Ready);
            });

            bus.UsingRabbitMq((context, rabbitMq) =>
            {
                var connectionString = configuration.GetConnectionString("RabbitMq");
                if (string.IsNullOrWhiteSpace(connectionString)) throw new InvalidOperationException("Brak ConnectionStrings:RabbitMq.");
                rabbitMq.Host(new Uri(connectionString));
                rabbitMq.MessageTopology.SetEntityNameFormatter(new ContractEntityNameFormatter(rabbitMq.MessageTopology.EntityNameFormatter));
                rabbitMq.ConfigureEndpoints(context);
            });
        });
        return services;
    }

    /// <summary>
    /// Search index queue: a Meilisearch outage must heal without <c>_error</c>, in order and without republishing.
    /// <list type="bullet">
    /// <item>In-process exponential retry (100 ms growing to a 1 min cap, about 13 min in total): the message stays unacked
    /// at the head of the queue, each attempt in a new inbox transaction, and the next ones wait behind it. The budget stays
    /// below RabbitMQ's 30 min <c>consumer_timeout</c>.</item>
    /// <item>Kill switch: if an outage outlasts the budget, the first fault stops the endpoint for a minute, so the rest of
    /// the queue waits instead of burning its retries into <c>_error</c>.</item>
    /// </list>
    /// Delayed or scheduled redelivery is not used: on RabbitMQ both need the delayed-message-exchange plugin, which the
    /// broker image (<c>rabbitmq:4</c>) does not ship, and a redelivered message would go to the back of the queue.
    /// </summary>
    private static void ConfigureSearchIndexRecovery(IReceiveEndpointConfigurator endpoint)
    {
        endpoint.UseKillSwitch(killSwitch => killSwitch
            .SetActivationThreshold(1)
            .SetTripThreshold(1)
            .SetTrackingPeriod(TimeSpan.FromMinutes(1))
            .SetRestartTimeout(TimeSpan.FromMinutes(1))
            .SetExceptionFilter(filter => filter.Handle<SearchUnavailableException>()));
        endpoint.UseMessageRetry(retry => retry.Exponential(
            20, TimeSpan.FromMilliseconds(100), TimeSpan.FromMinutes(1), TimeSpan.FromMilliseconds(200)));
    }
}
