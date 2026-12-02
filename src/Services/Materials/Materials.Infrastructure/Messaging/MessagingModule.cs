using MassTransit;
using Materials.Infrastructure.Outbox;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Messaging;

/// <summary>
/// Transport zdarzeń wg <c>Events:Transport</c>: <c>none</c> — <see cref="NullEventTransport"/>, bez magistrali;
/// <c>rabbitmq</c> — MassTransit na RabbitMQ: <see cref="MassTransitEventTransport"/> dla dispatchera outboxa (outbox zostaje
/// własny, D2), konsumenci zgłoszeni przez konteksty, sprawdzenie zdrowia brokera w raporcie <c>/health</c> (nie w <c>/health/ready</c>).
/// </summary>
/// <remarks>
/// Topologia (domyślna MassTransit, nazwy stałe): exchange typu wiadomości <see cref="MessagingTopology.ExchangeFor"/>;
/// konsument dostaje kolejkę <see cref="MessagingConsumer.QueueName"/> (i exchange o tej nazwie) związaną z exchange'ami
/// typów, które konsumuje. Błąd techniczny — ponowienia przyrostowe (<see cref="RabbitMqOptions.RetryLimit"/>), potem
/// kolejka <c>{kolejka}_error</c>; wiadomość odrzucona jako wadliwa (<see cref="MessageRejectedException"/> bez
/// <c>Retryable</c>) idzie do <c>_error</c> od razu. Start hosta nie czeka na brokera: niedostępny broker nie blokuje
/// żądań HTTP, a wiadomości czekają w outboxie.
/// </remarks>
public static class MessagingModule
{
    public const string HealthCheckName = "rabbitmq";

    public static IServiceCollection AddMessaging(
        this IServiceCollection services, IConfiguration configuration, IEnumerable<MessagingConsumer> consumers)
    {
        var transport = configuration.GetSection(EventsOptions.Section)[nameof(EventsOptions.Transport)] ?? EventsOptions.NoTransport;
        if (!string.Equals(transport, EventsOptions.RabbitMqTransport, StringComparison.Ordinal))
        {
            // Inna wartość niż none/rabbitmq zatrzymuje start (walidacja EventsOptions w AddOutbox).
            services.AddSingleton<IEventTransport, NullEventTransport>();
            return services;
        }

        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => !string.IsNullOrWhiteSpace(o.Host),
                $"Events:Transport={EventsOptions.RabbitMqTransport} wymaga ustawienia {RabbitMqOptions.Section}:{nameof(RabbitMqOptions.Host)}.")
            .ValidateOnStart();

        services.AddSingleton<IEventTransport, MassTransitEventTransport>();
        services.AddMassTransit(bus =>
        {
            foreach (var consumer in consumers)
                bus.AddConsumer(consumer.ConsumerType).Endpoint(e => e.Name = consumer.QueueName);

            bus.AddConfigureEndpointsCallback((context, _, endpoint) =>
            {
                var options = context.GetRequiredService<IOptions<RabbitMqOptions>>().Value;
                endpoint.UseMessageRetry(retry =>
                {
                    retry.Ignore<MessageRejectedException>(e => !e.Retryable);
                    retry.Incremental(options.RetryLimit, options.RetryInitialInterval, options.RetryIntervalIncrement);
                });
            });

            bus.ConfigureHealthCheckOptions(health =>
            {
                health.Name = HealthCheckName;
                health.MinimalFailureStatus = HealthStatus.Unhealthy;
                // Tylko raport /health (monitoring): serwis obsługuje HTTP bez brokera, więc broker nie wpływa na /health/ready.
                health.Tags.Clear();
            });

            bus.UsingRabbitMq((context, rabbit) =>
            {
                var options = context.GetRequiredService<IOptions<RabbitMqOptions>>().Value;
                rabbit.Host(options.Host, (ushort)options.Port, options.VirtualHost, host =>
                {
                    if (options.Username is { Length: > 0 } username)
                        host.Username(username);
                    if (options.Password is { Length: > 0 } password)
                        host.Password(password);
                    if (options.UseSsl)
                        host.UseSsl(_ => { });
                    host.PublisherConfirmation = true; // publikacja kończy się po potwierdzeniu brokera
                });
                rabbit.MessageTopology.SetEntityNameFormatter(new ContractEntityNameFormatter(rabbit.MessageTopology.EntityNameFormatter));
                rabbit.ConfigureEndpoints(context);
            });
        });

        // Start hosta nie czeka na połączenie z brokerem (domyślne MassTransit, zapisane jawnie).
        services.Configure<MassTransitHostOptions>(o => o.WaitUntilStarted = false);
        return services;
    }
}
