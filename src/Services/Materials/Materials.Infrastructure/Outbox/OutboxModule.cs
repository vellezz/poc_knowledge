using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Outbox;

public static class OutboxModule
{
    /// <summary>
    /// Dispatcher i opcje. Źródła outboxa rejestrują moduły (<c>AddEfOutboxSource</c>), transport
    /// (<see cref="IEventTransport"/>, wg <c>Events:Transport</c>) — <c>Materials.Infrastructure.Messaging.MessagingModule</c>.
    /// </summary>
    public static IServiceCollection AddOutbox(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<OutboxOptions>().Bind(configuration.GetSection(OutboxOptions.Section)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<EventsOptions>().Bind(configuration.GetSection(EventsOptions.Section)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<EventsOptions>, EventsOptionsValidator>();

        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<OutboxDispatcher>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxDispatcher>());
        return services;
    }

    private sealed class EventsOptionsValidator : IValidateOptions<EventsOptions>
    {
        public ValidateOptionsResult Validate(string? name, EventsOptions options)
            => options.Transport is EventsOptions.NoTransport or EventsOptions.RabbitMqTransport
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail(
                    $"Nieobsługiwana wartość Events:Transport '{options.Transport}'. Obsługiwane: '{EventsOptions.NoTransport}', '{EventsOptions.RabbitMqTransport}'.");
    }
}
