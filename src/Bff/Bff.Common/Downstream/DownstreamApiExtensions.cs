using System.Net;
using Bff.Common.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Timeout;
using Refit;

namespace Bff.Common.Downstream;

public static class DownstreamApiExtensions
{
    public static IHttpClientBuilder AddDownstreamApi<TApi>(this IServiceCollection services, IConfiguration configuration, string name)
        where TApi : class
    {
        var section = $"Downstream:{name}";
        var options = services.AddOptions<DownstreamOptions>(name).BindConfiguration(section).ValidateDataAnnotations();
        if (!BuildTimeDocumentGeneration.IsRunning)
            options.ValidateOnStart();

        var client = services
            .AddHttpClient(name, (provider, http) =>
                http.BaseAddress = new Uri(provider.GetRequiredService<IOptionsMonitor<DownstreamOptions>>().Get(name).BaseAddress!))
            .AddTypedClient(http => RestService.For<TApi>(http));

        client.AddStandardResilienceHandler().Configure(options =>
        {
            configuration.GetSection($"{section}:Resilience").Bind(options); // sekcja opcjonalna: jej brak to wartości domyślne
            options.Retry.DisableForUnsafeHttpMethods();
            options.CircuitBreaker.ShouldHandle = args => ValueTask.FromResult(IsServiceFailure(args.Outcome));
        });

        return client;
    }

    private static bool IsServiceFailure(Outcome<HttpResponseMessage> outcome) => outcome switch
    {
        { Exception: HttpRequestException or TimeoutRejectedException } => true,
        { Result.StatusCode: HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout } => true,
        _ => false,
    };

    public static IHttpClientBuilder AddUserTokenForwarding(this IHttpClientBuilder client)
    {
        client.Services.AddHttpContextAccessor();
        client.Services.AddTransient<UserTokenForwardingHandler>();
        return client.AddHttpMessageHandler<UserTokenForwardingHandler>();
    }
}
