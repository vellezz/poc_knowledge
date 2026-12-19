using System.Net;
using Media.Application;
using Media.Application.Ports;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure.Vimeo;

public static class VimeoModule
{
    public const string ApiClient = "Vimeo";

    public const string UploadClient = "VimeoUpload";

    public static IServiceCollection AddVimeo(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AudioOptions>().Bind(configuration.GetSection(AudioOptions.Section)).ValidateOnStart();
        services.AddOptions<VimeoOptions>().Bind(configuration.GetSection(VimeoOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => o.BaseAddress is { IsAbsoluteUri: true, Scheme: "http" or "https" }, "Vimeo:BaseAddress musi być adresem http lub https.")
            .Validate(o => o.AbandonedUploadAfter > TimeSpan.Zero, "Vimeo:AbandonedUploadAfter musi być dłuższe od zera.")
            .Validate<IOptions<AudioOptions>>(
                (o, audio) => audio.Value.Provider != AudioProvider.Vimeo || !string.IsNullOrWhiteSpace(o.AccessToken),
                "Audio:Provider to Vimeo, więc wymagany jest Vimeo:AccessToken.")
            .ValidateOnStart();
        services.AddSingleton(sp => new MediaSettings(
            sp.GetRequiredService<IOptions<AudioOptions>>().Value.Provider, sp.GetRequiredService<IOptions<VimeoOptions>>().Value.MaxVideoBytes));

        services.AddHttpClient(ApiClient, (sp, http) => http.BaseAddress = sp.GetRequiredService<IOptions<VimeoOptions>>().Value.BaseAddress)
            .RedactLoggedHeaders(["Authorization"])
            .AddStandardResilienceHandler().Configure(options =>
            {
                configuration.GetSection("Vimeo:Resilience").Bind(options);
                // A 429 tells when to come back, so it is neither repeated nor a fault.
                options.Retry.ShouldHandle = args => ValueTask.FromResult(
                    args.Outcome.Result?.StatusCode != HttpStatusCode.TooManyRequests && HttpClientResiliencePredicates.IsTransient(args.Outcome));
                options.Retry.DisableForUnsafeHttpMethods();
                options.CircuitBreaker.ShouldHandle = args => ValueTask.FromResult(
                    args.Outcome.Result?.StatusCode != HttpStatusCode.TooManyRequests && HttpClientResiliencePredicates.IsTransient(args.Outcome));
            });
        // The address of an upload is itself the permission: no token is sent to it and it is not logged.
        services.AddHttpClient(UploadClient, http => http.Timeout = Timeout.InfiniteTimeSpan).RemoveAllLoggers();

        services.AddMemoryCache();
        services.AddSingleton<IVideoPlatform, VimeoVideoPlatform>();
        return services;
    }
}
