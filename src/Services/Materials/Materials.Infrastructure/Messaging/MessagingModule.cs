using System.Data;
using MassTransit;
using MassTransit.Monitoring;
using Materials.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Messaging;

public static class MessagingModule
{
    public const string QueuePrefix = MaterialsDbContext.Schema;

    public static IServiceCollection AddMessaging(
        this IServiceCollection services, IConfiguration configuration, OutboxDelivery outboxDelivery,
        Action<IBusRegistrationConfigurator>? configureConsumers)
    {

        services.AddMassTransit(bus =>
        {
            bus.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter(QueuePrefix, includeNamespace: false));
            configureConsumers?.Invoke(bus);

            bus.AddEntityFrameworkOutbox<MaterialsDbContext>(outbox =>
            {
                outbox.UseSqlServer();
                outbox.IsolationLevel = IsolationLevel.ReadCommitted;
                outbox.UseBusOutbox(busOutbox =>
                {
                    if (outboxDelivery == OutboxDelivery.Disabled) busOutbox.DisableDeliveryService();
                });
            });

            bus.AddConfigureEndpointsCallback((context, _, endpoint) =>
            {
                endpoint.UseMessageRetry(retry => retry.Intervals(100, 500, 1000, 5000)); // the template's retries
                endpoint.UseEntityFrameworkOutbox<MaterialsDbContext>(context);
                if (endpoint is IRabbitMqReceiveEndpointConfigurator rabbitMq) rabbitMq.SetQuorumQueue();
            });

            bus.UsingRabbitMq((context, rabbitMq) =>
            {
                var connectionString = configuration.GetConnectionString("RabbitMq");
                if (string.IsNullOrWhiteSpace(connectionString)) throw new InvalidOperationException("Brak ConnectionStrings:RabbitMq.");
                rabbitMq.Host(new Uri(connectionString));
                rabbitMq.ConfigureEndpoints(context);
            });
        });
        services.Remove(services.Single(d =>
            d.ServiceType == typeof(IConfigureOptions<HealthCheckServiceOptions>) && d.ImplementationType == typeof(ConfigureBusHealthCheckServiceOptions)));
        return services;
    }
}
