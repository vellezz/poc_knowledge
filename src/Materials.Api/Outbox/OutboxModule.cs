using Materials.Shared.Outbox;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Materials.Api.Outbox;

public static class OutboxModule
{
    /// <summary>Dispatcher, opcje i transport. Źródła outboxa rejestrują moduły (<c>AddEfOutboxSource</c>).</summary>
    public static IServiceCollection AddOutbox(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<OutboxOptions>().Bind(configuration.GetSection(OutboxOptions.Section)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<EventsOptions>().Bind(configuration.GetSection(EventsOptions.Section)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<EventsOptions>, EventsOptionsValidator>();

        services.TryAddSingleton(TimeProvider.System);
        // Jedyny transport do czasu zadania z brokerem; inna wartość jest odrzucana przy starcie (EventsOptionsValidator).
        services.AddSingleton<IEventTransport, NullEventTransport>();

        services.AddSingleton<OutboxDispatcher>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxDispatcher>());
        return services;
    }

    private sealed class EventsOptionsValidator : IValidateOptions<EventsOptions>
    {
        public ValidateOptionsResult Validate(string? name, EventsOptions options)
            => string.Equals(options.Transport, EventsOptions.NoTransport, StringComparison.Ordinal)
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail(
                    $"Nieobsługiwana wartość Events:Transport '{options.Transport}'. Obsługiwana jest tylko '{EventsOptions.NoTransport}'.");
    }
}
