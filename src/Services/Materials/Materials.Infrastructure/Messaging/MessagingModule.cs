using System.Data;
using MassTransit;
using Materials.Application.BuildingBlocks;
using Materials.Infrastructure.Persistence.Write;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Infrastructure.Messaging;

public static class MessagingModule
{
    public const string QueuePrefix = MaterialsWriteDbContext.Schema;

    public const string HealthCheckName = "rabbitmq";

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

            bus.AddConfigureEndpointsCallback((context, _, endpoint) =>
            {
                endpoint.UseMessageRetry(retry => retry.Intervals(100, 500, 1000, 5000)); // the template's retries
                endpoint.UseEntityFrameworkOutbox<MaterialsWriteDbContext>(context);
                if (endpoint is IRabbitMqReceiveEndpointConfigurator rabbitMq) rabbitMq.SetQuorumQueue();
            });

            bus.ConfigureHealthCheckOptions(health =>
            {
                health.Name = HealthCheckName;
                health.MinimalFailureStatus = HealthStatus.Unhealthy;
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
}
