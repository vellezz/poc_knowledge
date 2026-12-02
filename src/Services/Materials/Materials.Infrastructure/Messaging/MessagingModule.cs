using System.Data;
using MassTransit;
using Materials.Application.BuildingBlocks;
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

    /// <summary>Nazwa sprawdzenia zdrowia połączenia magistrali (tylko raport <c>/health</c>).</summary>
    public const string HealthCheckName = "rabbitmq";

    /// <summary>
    /// Kolejka indeksowania wyszukiwania (konsumenci <c>ContentPublished</c> i <c>ContentWithdrawn</c> w Workerze). Indeks
    /// uzgadnia obecny stan materiału, więc dwa uzgodnienia nie mogą biec naraz (starszy odczyt nadpisałby nowszy): jeden
    /// aktywny konsument w całym klastrze (RabbitMQ single active consumer) i jedna wiadomość naraz.
    /// </summary>
    public const string SearchIndexQueue = QueuePrefix + "-search-index";

    /// <summary>Ponowienia konsumentów (wzorzec): 100 ms, 500 ms, 1 s, 5 s, potem kolejka <c>_error</c>.</summary>
    private static readonly TimeSpan[] RetryIntervals =
        [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5)];

    /// <summary>
    /// Ponowienia indeksowania: te same krótkie, potem 15 s, 30 s i co minutę do łącznie ~14 min. Awaria albo restart
    /// Meilisearch (sekundy–minuty) leczy się sama: wiadomość czeka na czele kolejki (niepotwierdzona, każda próba w nowej
    /// transakcji inboxa), a następne czekają za nią — kolejność zostaje, do <c>_error</c> nic nie trafia. Opóźnione
    /// ponowne dostarczenie MassTransit wymagałoby wtyczki delayed-exchange RabbitMQ albo harmonogramu, których serwis nie ma;
    /// kill switch zatrzymuje kolejkę dopiero po progu, a wiadomości sprzed progu i tak trafiają do <c>_error</c>. Limit jest
    /// krótszy niż domyślny limit potwierdzenia RabbitMQ (30 min).
    /// </summary>
    private static readonly TimeSpan[] SearchIndexRetryIntervals =
        [.. RetryIntervals, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30), .. Enumerable.Repeat(TimeSpan.FromMinutes(1), 12)];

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
                endpoint.UseMessageRetry(retry => retry.Intervals(searchIndex ? SearchIndexRetryIntervals : RetryIntervals));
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
                // Tylko raport /health (monitoring): proces pracuje bez brokera, więc broker nie wpływa na /health/ready.
                health.Tags.Clear();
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
}
